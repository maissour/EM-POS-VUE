using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;
using Presentation.Settings;
using Service.Interface;

namespace Presentation.Email;

/// <summary>Sends emails through the SMTP server in Email:Smtp.</summary>
public sealed class SmtpEmailSender(IOptions<EmailSettings> options) : IEmailSender
{
    private readonly EmailSettings _settings = options.Value;

    public async Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        using var mail = new MailMessage
        {
            From = new MailAddress(_settings.FromAddress!, _settings.FromName),
            Subject = message.Subject,
            Body = message.TextBody,
            IsBodyHtml = false,
        };
        mail.To.Add(message.To);
        mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(message.HtmlBody, null, "text/html"));

        using var client = new SmtpClient(_settings.Smtp.Host, _settings.Smtp.Port)
        {
            EnableSsl = _settings.Smtp.EnableSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
        };

        if (!string.IsNullOrEmpty(_settings.Smtp.Username))
        {
            client.Credentials = new NetworkCredential(_settings.Smtp.Username, _settings.Smtp.Password);
        }

        await client.SendMailAsync(mail, ct);
    }
}

/// <summary>
/// Development only: writes the email (including links) to the console log instead of sending it.
/// Never used outside Development, because the log would then contain password-reset links.
/// </summary>
public sealed class DevelopmentEmailSender(ILogger<DevelopmentEmailSender> logger) : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        logger.LogWarning(
            "DEV EMAIL (not sent, Email:Smtp:Host is empty)\nTo: {To}\nSubject: {Subject}\n\n{Body}",
            message.To, message.Subject, message.TextBody);

        return Task.CompletedTask;
    }
}

/// <summary>Outside Development without SMTP settings: drops emails and logs an error (without their content).</summary>
public sealed class DisabledEmailSender(ILogger<DisabledEmailSender> logger) : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        logger.LogError("Email \"{Subject}\" was not sent: configure the Email:Smtp section.", message.Subject);
        return Task.CompletedTask;
    }
}
