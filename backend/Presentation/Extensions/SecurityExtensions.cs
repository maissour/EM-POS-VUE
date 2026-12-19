using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Presentation.Settings;
using Service.Application;
using Service.Interface;
using Service.Settings;

namespace Presentation.Extensions;

public static class RateLimitPolicies
{
    /// <summary>Login, register, change-password: RateLimiting:AuthPermitLimit (default 10/min per IP; slows down password guessing).</summary>
    public const string Auth = "auth";

    /// <summary>Refresh, logout, sessions: RateLimiting:RefreshPermitLimit (default 30/min per IP).</summary>
    public const string Refresh = "refresh";
}

public static class SecurityExtensions
{
    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        // Settings are validated at startup: the app refuses to start with a missing/weak signing key.
        services.AddOptions<JwtSettings>()
            .Bind(configuration.GetSection(JwtSettings.SectionName))
            .ValidateDataAnnotations()
            .Validate(s => s.SessionLifetimeDays >= s.RefreshTokenDays,
                "Jwt:SessionLifetimeDays must be greater than or equal to Jwt:RefreshTokenDays.")
            .Validate(s => s.NonPersistentSessionHours <= s.SessionLifetimeDays * 24,
                "Jwt:NonPersistentSessionHours must not exceed Jwt:SessionLifetimeDays.")
            .ValidateOnStart();

        services.AddOptions<RefreshTokenCookieSettings>()
            .Bind(configuration.GetSection(RefreshTokenCookieSettings.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtSettings>>((options, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;

                options.MapInboundClaims = false; // keep "sub", "role", "sid"... as issued
                options.SaveToken = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = jwt.CreateSigningKey(),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256], // blocks "alg: none" / algorithm confusion
                    RequireSignedTokens = true,
                    RequireExpirationTime = true,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30), // default is 5 minutes
                    NameClaimType = JwtRegisteredClaimNames.Name,
                    RoleClaimType = TokenService.RoleClaimType,
                };

                options.Events = new JwtBearerEvents
                {
                    // A valid signature is not enough: the session must not have been logged out / revoked.
                    OnTokenValidated = async context =>
                    {
                        var principal = context.Principal;
                        var sub = principal?.FindFirstValue(JwtRegisteredClaimNames.Sub);
                        var sid = principal?.FindFirstValue(JwtRegisteredClaimNames.Sid);

                        if (!int.TryParse(sub, NumberStyles.None, CultureInfo.InvariantCulture, out var userId) || string.IsNullOrEmpty(sid))
                        {
                            context.Fail("Token is missing required claims.");
                            return;
                        }

                        var authService = context.HttpContext.RequestServices.GetRequiredService<IAuthService>();
                        if (!await authService.IsSessionActiveAsync(userId, sid, context.HttpContext.RequestAborted))
                        {
                            context.Fail("Session has been revoked.");
                        }
                    },
                };
            });

        // Secure by default: every endpoint requires a valid access token unless it has [AllowAnonymous].
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        return services;
    }

    public static IServiceCollection AddAuthRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(RateLimitSettings.SectionName);
        services.AddOptions<RateLimitSettings>().Bind(section).ValidateDataAnnotations().ValidateOnStart();

        var limits = section.Get<RateLimitSettings>() ?? new RateLimitSettings();
        var window = TimeSpan.FromSeconds(limits.WindowSeconds);

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.OnRejected = async (context, cancellationToken) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                }

                var problemDetailsService = context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
                await problemDetailsService.WriteAsync(new ProblemDetailsContext
                {
                    HttpContext = context.HttpContext,
                    ProblemDetails = new ProblemDetails
                    {
                        Status = StatusCodes.Status429TooManyRequests,
                        Title = "Too many requests",
                        Detail = "Too many attempts. Please try again later.",
                    },
                });
            };

            options.AddPolicy(RateLimitPolicies.Auth, context =>
                RateLimitPartition.GetFixedWindowLimiter(GetClientIp(context), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = limits.AuthPermitLimit,
                    Window = window,
                    QueueLimit = 0,
                }));

            options.AddPolicy(RateLimitPolicies.Refresh, context =>
                RateLimitPartition.GetFixedWindowLimiter(GetClientIp(context), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = limits.RefreshPermitLimit,
                    Window = window,
                    QueueLimit = 0,
                }));
        });

        return services;
    }

    public static IServiceCollection AddApiCors(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(CorsSettings.SectionName);
        services.Configure<CorsSettings>(section);

        var origins = (section.Get<CorsSettings>()?.AllowedOrigins ?? [])
            .Where(o => !string.IsNullOrWhiteSpace(o))
            .Select(o => o.TrimEnd('/'))
            .ToArray();

        services.AddCors(options => options.AddDefaultPolicy(policy =>
        {
            if (origins.Length > 0)
            {
                // AllowCredentials is required for the browser to send/receive the refresh token cookie.
                policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod().AllowCredentials();
            }
        }));

        return services;
    }

    private static string GetClientIp(HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}
