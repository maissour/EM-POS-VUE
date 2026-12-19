using Domain.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Service.Application;
using Service.Interface;

namespace Service;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the application services. JwtSettings must be bound by the host (see Presentation).
    /// </summary>
    public static IServiceCollection AddServices(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);

        // PBKDF2-HMAC-SHA512. 210,000 iterations follows the current OWASP recommendation.
        services.Configure<PasswordHasherOptions>(options => options.IterationCount = 210_000);
        services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();

        services.AddSingleton<ITokenService, TokenService>();
        services.AddScoped<IAuthService, AuthService>();

        // Emails are queued here and sent by a background service registered by the host.
        services.AddSingleton<EmailQueue>();
        services.AddSingleton<IEmailQueue>(sp => sp.GetRequiredService<EmailQueue>());

        return services;
    }
}
