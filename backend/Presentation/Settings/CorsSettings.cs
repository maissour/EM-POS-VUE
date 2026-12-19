namespace Presentation.Settings;

/// <summary>
/// Bound from the "Cors" section. Origins of browser frontends allowed to call the API with credentials
/// (e.g. "http://localhost:4200"). Exact scheme + host + port, no trailing slash.
/// Also used by <see cref="Filters.ValidateOriginAttribute"/> for CSRF protection.
/// </summary>
public sealed class CorsSettings
{
    public const string SectionName = "Cors";

    public string[] AllowedOrigins { get; set; } = [];
}
