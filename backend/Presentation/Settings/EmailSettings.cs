using System.ComponentModel.DataAnnotations;

namespace Presentation.Settings;

/// <summary>
/// Bound from the "Email" section. Leave Smtp:Host empty in Development to log emails to the console instead.
/// Set Email__Smtp__Password with an environment variable or a secret store, never in appsettings.json.
/// </summary>
public sealed class EmailSettings
{
    public const string SectionName = "Email";

    /// <summary>Required (and checked) only when Smtp:Host is set; see AddEmail.</summary>
    public string? FromAddress { get; set; }

    [StringLength(100)]
    public string FromName { get; set; } = "Template";

    public SmtpSettings Smtp { get; set; } = new();

    public bool IsSmtpConfigured => !string.IsNullOrWhiteSpace(Smtp.Host);
}

public sealed class SmtpSettings
{
    public string? Host { get; set; }

    [Range(1, 65535)]
    public int Port { get; set; } = 587;

    /// <summary>STARTTLS / TLS. Keep it on outside a local test server.</summary>
    public bool EnableSsl { get; set; } = true;

    public string? Username { get; set; }

    public string? Password { get; set; }
}
