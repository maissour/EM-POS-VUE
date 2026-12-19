using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Service.Settings;

/// <summary>
/// Bound from the "Jwt" section of appsettings.json and validated at startup.
/// </summary>
public sealed class JwtSettings
{
    public const string SectionName = "Jwt";

    /// <summary>Minimum signing key length. 64 random characters is well above the 256 bits HS256 needs.</summary>
    public const int MinSigningKeyLength = 64;

    [Required]
    public string Issuer { get; set; } = string.Empty;

    [Required]
    public string Audience { get; set; } = string.Empty;

    /// <summary>
    /// HMAC-SHA256 secret. Never commit a production key: set it with the environment variable
    /// <c>Jwt__SigningKey</c> (or a secret store). Generate one with a cryptographic RNG.
    /// </summary>
    [Required(ErrorMessage = "Jwt:SigningKey is not configured. Set it in appsettings.Development.json or the Jwt__SigningKey environment variable.")]
    [MinLength(MinSigningKeyLength, ErrorMessage = "Jwt:SigningKey must be at least 64 characters long.")]
    public string SigningKey { get; set; } = string.Empty;

    /// <summary>Access token lifetime. Keep it short: the token cannot be "un-issued".</summary>
    [Range(1, 60)]
    public int AccessTokenMinutes { get; set; } = 15;

    /// <summary>Lifetime of each refresh token. Every refresh issues a new one (rotation).</summary>
    [Range(1, 90)]
    public int RefreshTokenDays { get; set; } = 7;

    /// <summary>Absolute session limit: after this, the user must log in again no matter how often they refresh.</summary>
    [Range(1, 365)]
    public int SessionLifetimeDays { get; set; } = 30;

    /// <summary>
    /// Absolute session limit when "remember me" is NOT checked. The cookie also has no expiry date,
    /// so the browser drops it when it closes.
    /// </summary>
    [Range(1, 168)]
    public int NonPersistentSessionHours { get; set; } = 24;

    public SymmetricSecurityKey CreateSigningKey() => new(Encoding.UTF8.GetBytes(SigningKey));
}
