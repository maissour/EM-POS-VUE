using Domain.Models;

namespace Repository.Interface;

/// <summary>
/// Data access for users, roles and refresh tokens.
/// Emails passed to this repository must already be normalized (trimmed + lower-cased).
/// </summary>
public interface IAuthRepository
{
    // ---------- Users & roles ----------

    Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken ct = default);

    /// <summary>True once at least one account exists.</summary>
    Task<bool> AnyUserAsync(CancellationToken ct = default);

    /// <summary>True when a user already has this national identity number (stored as its digits).</summary>
    Task<bool> NationalIdentityNumberExistsAsync(string nin, CancellationToken ct = default);

    /// <summary>Returns the user with its roles, or null.</summary>
    Task<User?> GetUserByEmailAsync(string normalizedEmail, CancellationToken ct = default);

    /// <summary>Returns the user with its roles, or null.</summary>
    Task<User?> GetUserByIdAsync(int userId, CancellationToken ct = default);

    Task<Role?> GetRoleByCodeAsync(string code, CancellationToken ct = default);

    /// <summary>Inserts the user (and its UserRoles). Returns false if the email is already taken.</summary>
    Task<bool> TryAddUserAsync(User user, CancellationToken ct = default);

    Task UpdatePasswordHashAsync(int userId, string passwordHash, CancellationToken ct = default);

    /// <summary>
    /// In one transaction: stores the new password hash, revokes every active session of the user
    /// and inserts <paramref name="newSessionToken"/> (the fresh session of the device that changed the password).
    /// </summary>
    Task ChangePasswordAsync(int userId, string passwordHash, DateTime revokedAt, RefreshToken newSessionToken, CancellationToken ct = default);

    // ---------- Refresh tokens ----------

    Task AddRefreshTokenAsync(RefreshToken token, CancellationToken ct = default);

    /// <summary>Returns the token with its user and the user's roles, or null.</summary>
    Task<RefreshToken?> GetRefreshTokenByHashAsync(string tokenHash, CancellationToken ct = default);

    /// <summary>
    /// Atomically revokes <paramref name="currentTokenId"/> (only if it is still active) and inserts <paramref name="newToken"/>.
    /// Returns false if the current token was already revoked, e.g. because it was used concurrently.
    /// </summary>
    Task<bool> TryRotateRefreshTokenAsync(int currentTokenId, RefreshToken newToken, CancellationToken ct = default);

    /// <summary>Revokes every still-active token of a session (token family). Returns the number of revoked tokens.</summary>
    Task<int> RevokeTokenFamilyAsync(string familyId, DateTime revokedAt, string reason, CancellationToken ct = default);

    /// <summary>
    /// Revokes one session, but only if it belongs to <paramref name="userId"/> and is still active.
    /// Returns the number of revoked tokens (0 = no such active session for this user).
    /// </summary>
    Task<int> RevokeUserSessionAsync(int userId, string familyId, DateTime revokedAt, string reason, CancellationToken ct = default);

    /// <summary>
    /// The active token of each active session of the user (one per session), most recently active first.
    /// </summary>
    Task<List<RefreshToken>> GetActiveSessionTokensAsync(int userId, DateTime now, CancellationToken ct = default);

    /// <summary>Revokes every still-active token of the user (all sessions / devices).</summary>
    Task<int> RevokeAllUserTokensAsync(int userId, DateTime revokedAt, string reason, CancellationToken ct = default);

    /// <summary>True if the session still has an active (non-revoked, non-expired) refresh token.</summary>
    Task<bool> IsSessionActiveAsync(int userId, string familyId, DateTime now, CancellationToken ct = default);

    /// <summary>Removes the user's tokens whose lifetime has already ended (housekeeping).</summary>
    Task<int> DeleteExpiredTokensAsync(int userId, DateTime now, CancellationToken ct = default);

    // ---------- Password reset tokens ----------

    /// <summary>When the user's most recent password-reset token was created, or null.</summary>
    Task<DateTime?> GetLastPasswordResetRequestAsync(int userId, CancellationToken ct = default);

    /// <summary>Deletes the user's previous reset tokens and stores <paramref name="token"/>, in one transaction.</summary>
    Task ReplacePasswordResetTokenAsync(PasswordResetToken token, CancellationToken ct = default);

    Task<PasswordResetToken?> GetPasswordResetTokenByHashAsync(string tokenHash, CancellationToken ct = default);

    /// <summary>
    /// In one transaction: marks the reset token as used (only if it is still unused and not expired),
    /// stores the new password hash, revokes every session of the user and deletes the user's other reset tokens.
    /// Returns false if the token could not be claimed (already used, expired, or used concurrently).
    /// </summary>
    Task<bool> TryResetPasswordAsync(int resetTokenId, int userId, string passwordHash, DateTime now, CancellationToken ct = default);
}
