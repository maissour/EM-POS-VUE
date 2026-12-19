namespace Domain.Models;

/// <summary>
/// One-time token sent by email to reset a forgotten password (table: PasswordResetTokens).
/// Only the SHA-256 hash is stored, never the token itself.
/// </summary>
/// <remarks>
/// A user has at most one usable token: requesting a new one deletes the previous ones,
/// and a successful reset deletes them all.
/// </remarks>
public class PasswordResetToken
{
    public int Id { get; set; }

    public int UserId { get; set; }

    /// <summary>SHA-256 (hex) of the raw token put in the emailed link.</summary>
    public string TokenHash { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    /// <summary>The token cannot be used after this time (PasswordReset:TokenMinutes).</summary>
    public DateTime ExpiresAt { get; set; }

    /// <summary>Set when the token was used; a used token can never be used again.</summary>
    public DateTime? UsedAt { get; set; }

    /// <summary>Client IP of the "forgot password" request (audit only).</summary>
    public string? CreatedByIp { get; set; }

    public User User { get; set; } = null!;
}
