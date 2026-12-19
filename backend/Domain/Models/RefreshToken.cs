namespace Domain.Models;

/// <summary>
/// Server-side record of an issued refresh token (table: RefreshTokens).
/// Only the SHA-256 hash of the token is stored, never the token itself.
/// </summary>
/// <remarks>
/// All tokens created from one login share the same <see cref="FamilyId"/> (the "session").
/// Each refresh rotates the token: the old row is revoked and points to its replacement.
/// Presenting an already-rotated token again is treated as theft and revokes the whole family.
/// </remarks>
public class RefreshToken
{
    public int Id { get; set; }

    public int UserId { get; set; }

    /// <summary>SHA-256 (hex) of the raw token sent to the client.</summary>
    public string TokenHash { get; set; } = string.Empty;

    /// <summary>Session id shared by every token in a rotation chain. Also put in the access token as the "sid" claim.</summary>
    public string FamilyId { get; set; } = string.Empty;

    /// <summary>When the session (family) started, i.e. the login time. Copied to every rotated token.</summary>
    public DateTime SessionStartedAt { get; set; }

    /// <summary>When this token was issued (login or last refresh = last activity of the session).</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>When this particular token stops being usable (sliding lifetime).</summary>
    public DateTime ExpiresAt { get; set; }

    /// <summary>Absolute end of the session; rotation can never extend a session past this.</summary>
    public DateTime SessionExpiresAt { get; set; }

    /// <summary>
    /// "Remember me" was checked at login. True: the cookie survives a browser restart.
    /// False: browser-session cookie and a short absolute lifetime (Jwt:NonPersistentSessionHours).
    /// Copied to every rotated token.
    /// </summary>
    public bool IsPersistent { get; set; }

    public DateTime? RevokedAt { get; set; }

    /// <summary>Why the token was revoked: see <see cref="RefreshTokenRevokeReasons"/>.</summary>
    public string? RevokedReason { get; set; }

    /// <summary>Hash of the token that replaced this one during rotation.</summary>
    public string? ReplacedByTokenHash { get; set; }

    /// <summary>Client IP at issue time (risk signal only, not enforced).</summary>
    public string? CreatedByIp { get; set; }

    /// <summary>Client user-agent at issue time (risk signal only, not enforced).</summary>
    public string? UserAgent { get; set; }

    public User User { get; set; } = null!;
}

/// <summary>
/// Values stored in <see cref="RefreshToken.RevokedReason"/>.
/// </summary>
public static class RefreshTokenRevokeReasons
{
    public const string Rotated = "Rotated";
    public const string Logout = "Logout";
    public const string LogoutAllDevices = "LogoutAllDevices";
    public const string ReuseDetected = "ReuseDetected";
    public const string SessionRevoked = "SessionRevoked";
    public const string PasswordChanged = "PasswordChanged";
    public const string PasswordReset = "PasswordReset";
}
