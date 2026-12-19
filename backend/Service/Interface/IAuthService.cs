using Service.DTOs;

namespace Service.Interface;

public interface IAuthService
{
    /// <summary>
    /// Creates a user with the USER role. There is no public sign-up: only a signed-in ADMIN or SUPERADMIN
    /// may create accounts. <paramref name="callerRoles"/> are the roles of the signed-in caller, or null
    /// when anonymous: Unauthorized then, Forbidden for a caller without a manager role. The one exception
    /// is the very first account of a new installation, created anonymously with the SUPERADMIN role.
    /// </summary>
    Task<ServiceResult<UserDto>> RegisterAsync(RegisterRequest request, IReadOnlyCollection<string>? callerRoles, CancellationToken ct = default);

    /// <summary>Checks credentials and starts a new session (new refresh-token family).</summary>
    Task<ServiceResult<AuthSession>> LoginAsync(LoginRequest request, ClientInfo client, CancellationToken ct = default);

    /// <summary>
    /// Rotates the refresh token and issues a new access token.
    /// Re-using an already rotated token revokes the whole session (theft detection).
    /// </summary>
    Task<ServiceResult<AuthSession>> RefreshAsync(string refreshToken, ClientInfo client, CancellationToken ct = default);

    /// <summary>
    /// Ends the session identified by the refresh token (or, if absent, by the access token's user/session claims).
    /// With <paramref name="allDevices"/>, ends every session of the user.
    /// </summary>
    Task LogoutAsync(string? refreshToken, int? userId, string? sessionId, bool allDevices, CancellationToken ct = default);

    /// <summary>Lists the user's active sessions; <paramref name="currentSessionId"/> is flagged as IsCurrent.</summary>
    Task<IReadOnlyList<SessionDto>> GetSessionsAsync(int userId, string currentSessionId, CancellationToken ct = default);

    /// <summary>Ends one of the user's sessions. Returns false if the user has no such active session.</summary>
    Task<bool> RevokeSessionAsync(int userId, string sessionId, CancellationToken ct = default);

    /// <summary>
    /// Verifies the current password, stores the new one, revokes ALL sessions of the user
    /// and starts a fresh session for the calling device.
    /// </summary>
    Task<ServiceResult<AuthSession>> ChangePasswordAsync(int userId, string sessionId, ChangePasswordRequest request, ClientInfo client, CancellationToken ct = default);

    /// <summary>
    /// Emails a one-time reset link. Fails with NotFound when no account uses the email.
    /// At most one email per account per minute (a repeat within the minute succeeds without a new email).
    /// </summary>
    Task<ServiceResult<bool>> ForgotPasswordAsync(ForgotPasswordRequest request, ClientInfo client, CancellationToken ct = default);

    /// <summary>
    /// Sets a new password with a reset token, then revokes every session of the user. Does not log in.
    /// </summary>
    Task<ServiceResult<bool>> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default);

    /// <summary>Used on every authenticated request so logout/revocation also invalidates outstanding access tokens.</summary>
    Task<bool> IsSessionActiveAsync(int userId, string sessionId, CancellationToken ct = default);
}
