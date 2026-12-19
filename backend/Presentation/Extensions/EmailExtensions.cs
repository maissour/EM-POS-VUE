using Presentation.Email;
using Presentation.Settings;
using Service.Interface;
using Service.Settings;

namespace Presentation.Extensions;

public static class EmailExtensions
{
    /// <summary>
    /// Password-reset settings, the email queue and its background sender.
    /// SMTP when Email:Smtp:Host is set; otherwise console logging in Development, and nothing elsewhere.
    /// </summary>
    public static IServiceCollection AddEmail(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddOptions<PasswordResetSettings>()
            .Bind(configuration.GetSection(PasswordResetSettings.SectionName))
            .ValidateDataAnnotations()
            .Validate(s => Uri.TryCreate(s.ResetUrl, UriKind.Absolute, out var uri) &&
                           (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) &&
                           string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment),
                "PasswordReset:ResetUrl must be an absolute http(s) URL without query string or fragment.")
            .ValidateOnStart();

        var section = configuration.GetSection(EmailSettings.SectionName);
        services.AddOptions<EmailSettings>()
            .Bind(section)
            .ValidateDataAnnotations()
            .Validate(s => !s.IsSmtpConfigured || System.Net.Mail.MailAddress.TryCreate(s.FromAddress, out _),
                "Email:FromAddress must be a valid email address when Email:Smtp:Host is set.")
            .ValidateOnStart();

        var settings = section.Get<EmailSettings>() ?? new EmailSettings();

        if (settings.IsSmtpConfigured)
        {
            services.AddSingleton<IEmailSender, SmtpEmailSender>();
        }
        else if (environment.IsDevelopment())
        {
            services.AddSingleton<IEmailSender, DevelopmentEmailSender>();
        }
        else
        {
            services.AddSingleton<IEmailSender, DisabledEmailSender>();
        }

        // Reads the EmailQueue registered by AddServices().
        services.AddHostedService<EmailBackgroundService>();

        return services;
    }
}
