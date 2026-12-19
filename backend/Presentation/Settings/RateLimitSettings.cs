using System.ComponentModel.DataAnnotations;

namespace Presentation.Settings;

/// <summary>
/// Bound from the "RateLimiting" section. Limits are per client IP and per fixed time window.
/// </summary>
public sealed class RateLimitSettings
{
    public const string SectionName = "RateLimiting";

    /// <summary>Login, register and change-password requests allowed per window.</summary>
    [Range(1, 100_000)]
    public int AuthPermitLimit { get; set; } = 10;

    /// <summary>Refresh, logout and session requests allowed per window.</summary>
    [Range(1, 100_000)]
    public int RefreshPermitLimit { get; set; } = 30;

    [Range(1, 3600)]
    public int WindowSeconds { get; set; } = 60;
}
