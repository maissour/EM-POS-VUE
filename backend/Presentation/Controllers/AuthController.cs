using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Presentation.Extensions;
using Presentation.Filters;
using Presentation.Settings;
using Service.Application;
using Service.DTOs;
using Service.Interface;

namespace Presentation.Controllers;

/// <summary>
/// Authentication endpoints.
/// - The access token (JWT) is returned in the JSON body: keep it in memory on the client.
/// - The refresh token is set as an HttpOnly, Secure, SameSite cookie scoped to /api/auth: JavaScript can never read it.
/// </summary>
/// <remarks>
/// Do NOT put [AllowAnonymous] on the class: it would override [Authorize] on the session/password actions.
/// </remarks>
[ApiController]
[Route("api/auth")]
[ValidateOrigin]
[RequestSizeLimit(16 * 1024)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Produces("application/json")]
public sealed class AuthController(IAuthService authService, IOptions<RefreshTokenCookieSettings> cookieSettings) : ControllerBase
{
    private const int MaxUserAgentLength = 512;

    private readonly RefreshTokenCookieSettings _cookie = cookieSettings.Value;

    /// <summary>
    /// A signed-in ADMIN or SUPERADMIN creates an account (role USER) for someone else; it is not logged in.
    /// There is no public sign-up: without a valid access token the answer is 401, and 403 for other roles.
    /// The one exception is the very first account of a new installation (no user yet): it is created
    /// anonymously and gets the SUPERADMIN role.
    /// </summary>
    [HttpPost("register")]
    [AllowAnonymous] // checked below: anonymous only while there is no account at all
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType<UserDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)] // email taken; NIN taken: errors.NationalIdentityNumber
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request, CancellationToken ct)
    {
        IReadOnlyCollection<string>? callerRoles = User.Identity?.IsAuthenticated == true
            ? User.FindAll(TokenService.RoleClaimType).Select(c => c.Value).ToList()
            : null;

        var result = await authService.RegisterAsync(request, callerRoles, ct);

        return result.Succeeded
            ? StatusCode(StatusCodes.Status201Created, result.Value)
            : ToProblem(result.Error);
    }

    /// <summary>Verifies credentials, returns an access token and sets the refresh token cookie.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var result = await authService.LoginAsync(request, GetClientInfo(), ct);
        if (!result.Succeeded)
        {
            return ToProblem(result.Error);
        }

        SetRefreshTokenCookie(result.Value);
        return Ok(result.Value.Response);
    }

    /// <summary>
    /// Exchanges the refresh token cookie for a new access token AND a new refresh token (rotation).
    /// Reusing an old refresh token revokes the whole session.
    /// </summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Refresh)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Refresh(CancellationToken ct)
    {
        var refreshToken = Request.Cookies[_cookie.Name];
        if (string.IsNullOrEmpty(refreshToken))
        {
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Unauthorized", detail: "Refresh token is missing.");
        }

        var result = await authService.RefreshAsync(refreshToken, GetClientInfo(), ct);
        if (!result.Succeeded)
        {
            DeleteRefreshTokenCookie();
            return ToProblem(result.Error);
        }

        SetRefreshTokenCookie(result.Value);
        return Ok(result.Value.Response);
    }

    /// <summary>
    /// Ends the current session (revokes its refresh tokens and invalidates its access tokens) and clears the cookie.
    /// Use ?allDevices=true to end every session of the user.
    /// </summary>
    [HttpPost("logout")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Refresh)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Logout([FromQuery] bool allDevices = false, CancellationToken ct = default)
    {
        var refreshToken = Request.Cookies[_cookie.Name];

        // Set by the JWT middleware when a valid (and not revoked) access token was sent.
        TryGetCurrentUser(out var userId, out var sessionId);

        await authService.LogoutAsync(refreshToken, userId, sessionId, allDevices, ct);

        DeleteRefreshTokenCookie();
        return NoContent();
    }

    /// <summary>Lists the active sessions (devices/browsers) of the logged-in user. The calling one has isCurrent = true.</summary>
    [HttpGet("sessions")]
    [Authorize]
    [EnableRateLimiting(RateLimitPolicies.Refresh)]
    [ProducesResponseType<IReadOnlyList<SessionDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetSessions(CancellationToken ct)
    {
        if (!TryGetCurrentUser(out var userId, out var sessionId))
        {
            return Unauthorized();
        }

        return Ok(await authService.GetSessionsAsync(userId.Value, sessionId, ct));
    }

    /// <summary>
    /// Ends one session of the logged-in user (e.g. "log out that lost phone").
    /// Its refresh token stops working and its access tokens are rejected immediately.
    /// </summary>
    [HttpDelete("sessions/{sessionId:length(32)}")]
    [Authorize]
    [EnableRateLimiting(RateLimitPolicies.Refresh)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RevokeSession(string sessionId, CancellationToken ct)
    {
        if (!TryGetCurrentUser(out var userId, out var currentSessionId))
        {
            return Unauthorized();
        }

        if (!await authService.RevokeSessionAsync(userId.Value, sessionId, ct))
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "Not Found", detail: "No active session with this id.");
        }

        if (sessionId == currentSessionId)
        {
            DeleteRefreshTokenCookie();
        }

        return NoContent();
    }

    /// <summary>
    /// Changes the password, then revokes ALL sessions of the user (every device, including any attacker)
    /// and starts a new session for this device: returns a new access token and sets a new refresh cookie.
    /// </summary>
    [HttpPost("change-password")]
    [Authorize]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken ct)
    {
        if (!TryGetCurrentUser(out var userId, out var sessionId))
        {
            return Unauthorized();
        }

        var result = await authService.ChangePasswordAsync(userId.Value, sessionId, request, GetClientInfo(), ct);
        if (!result.Succeeded)
        {
            return ToProblem(result.Error);
        }

        SetRefreshTokenCookie(result.Value);
        return Ok(result.Value.Response);
    }

    /// <summary>
    /// Emails a one-time password-reset link: 202, or 404 when no account uses the email.
    /// </summary>
    /// <remarks>
    /// The 404 tells callers which emails are registered (a product choice for a clearer UX).
    /// The per-IP rate limit (RateLimiting:AuthPermitLimit) keeps mass probing slow.
    /// </remarks>
    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request, CancellationToken ct)
    {
        var result = await authService.ForgotPasswordAsync(request, GetClientInfo(), ct);
        return result.Succeeded ? Accepted() : ToProblem(result.Error);
    }

    /// <summary>
    /// Sets a new password using the token from the reset email, then ends every session of the user.
    /// Does not log in: the user signs in with the new password.
    /// </summary>
    [HttpPost("reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request, CancellationToken ct)
    {
        var result = await authService.ResetPasswordAsync(request, ct);
        if (!result.Succeeded)
        {
            return ToProblem(result.Error);
        }

        DeleteRefreshTokenCookie();
        return NoContent();
    }

    // ------------------------------------------------------------------ helpers

    /// <summary>Reads the user id ("sub") and session id ("sid") of the validated access token, if any.</summary>
    private bool TryGetCurrentUser([System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out int? userId,
                                   [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? sessionId)
    {
        userId = int.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            ? id
            : null;
        sessionId = User.FindFirstValue(JwtRegisteredClaimNames.Sid);

        return userId is not null && !string.IsNullOrEmpty(sessionId);
    }

    private ClientInfo GetClientInfo()
    {
        var userAgent = Request.Headers.UserAgent.ToString();
        if (userAgent.Length > MaxUserAgentLength)
        {
            userAgent = userAgent[..MaxUserAgentLength];
        }

        return new ClientInfo(
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            string.IsNullOrEmpty(userAgent) ? null : userAgent);
    }

    /// <summary>
    /// "Remember me" sessions get an expiry date (the cookie survives a browser restart).
    /// Other sessions get a browser-session cookie; the server still enforces their expiry.
    /// </summary>
    private void SetRefreshTokenCookie(AuthSession session) =>
        Response.Cookies.Append(_cookie.Name, session.RefreshToken, CreateCookieOptions(
            session.IsPersistent
                ? new DateTimeOffset(DateTime.SpecifyKind(session.RefreshTokenExpiresAt, DateTimeKind.Utc))
                : null));

    private void DeleteRefreshTokenCookie() =>
        Response.Cookies.Delete(_cookie.Name, CreateCookieOptions(expires: null));

    private CookieOptions CreateCookieOptions(DateTimeOffset? expires) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = _cookie.SameSite,
        Path = _cookie.Path,
        Expires = expires,
        IsEssential = true,
    };

    private ObjectResult ToProblem(ServiceError error)
    {
        var (status, title) = error.Type switch
        {
            ServiceErrorType.Validation => (StatusCodes.Status400BadRequest, "Bad Request"),
            ServiceErrorType.Unauthorized => (StatusCodes.Status401Unauthorized, "Unauthorized"),
            ServiceErrorType.Conflict => (StatusCodes.Status409Conflict, "Conflict"),
            ServiceErrorType.NotFound => (StatusCodes.Status404NotFound, "Not Found"),
            ServiceErrorType.Forbidden => (StatusCodes.Status403Forbidden, "Forbidden"),
            _ => (StatusCodes.Status400BadRequest, "Bad Request"),
        };

        // An error about one field: same shape as model validation ("errors": { field: [message] }),
        // so the form can show it under that field.
        if (error.Field is not null)
        {
            var problem = new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                [error.Field] = [error.Message],
            })
            {
                Status = status,
                Title = title,
                Detail = error.Message,
            };
            return new ObjectResult(problem) { StatusCode = status, ContentTypes = { "application/problem+json" } };
        }

        return Problem(statusCode: status, title: title, detail: error.Message);
    }
}
