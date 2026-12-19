using System.ComponentModel.DataAnnotations;

namespace Presentation.Settings;

/// <summary>
/// Bound from the "RefreshTokenCookie" section. The cookie is always HttpOnly + Secure.
/// </summary>
public sealed class RefreshTokenCookieSettings
{
    public const string SectionName = "RefreshTokenCookie";

    /// <summary>The "__Secure-" prefix makes browsers refuse the cookie unless it is Secure and set over HTTPS.</summary>
    [Required]
    public string Name { get; set; } = "__Secure-refresh_token";

    /// <summary>The browser only sends the cookie to these endpoints (login/refresh/logout), not to the whole API.</summary>
    [Required]
    public string Path { get; set; } = "/api/auth";

    /// <summary>
    /// Strict when the frontend is on the same site as the API (recommended).
    /// Use None only for a cross-site frontend: CSRF protection then relies on the Origin check (Cors:AllowedOrigins).
    /// </summary>
    [AllowedValues(SameSiteMode.Strict, SameSiteMode.Lax, SameSiteMode.None)]
    public SameSiteMode SameSite { get; set; } = SameSiteMode.Strict;
}
