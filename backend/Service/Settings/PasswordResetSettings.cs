using System.ComponentModel.DataAnnotations;

namespace Service.Settings;

/// <summary>
/// Bound from the "PasswordReset" section of appsettings.json and validated at startup.
/// </summary>
public sealed class PasswordResetSettings
{
    public const string SectionName = "PasswordReset";

    /// <summary>
    /// Absolute URL of the frontend page that sets the new password, e.g. https://app.example.com/reset-password.
    /// The emailed link is this URL plus "?token=...".
    /// </summary>
    [Required(ErrorMessage = "PasswordReset:ResetUrl is not configured (the frontend's reset-password page URL).")]
    [Url]
    public string ResetUrl { get; set; } = string.Empty;

    /// <summary>How long a reset link stays valid. Keep it short: the link grants account access.</summary>
    [Range(5, 1440)]
    public int TokenMinutes { get; set; } = 30;
}
