namespace Service.Interface;

/// <summary>An email to send. <see cref="HtmlBody"/> must already be HTML-encoded where needed.</summary>
public sealed record EmailMessage(string To, string Subject, string TextBody, string HtmlBody);

/// <summary>
/// Queues emails so they are sent in the background: requests return without waiting for the mail server,
/// and "forgot password" answers in the same time whether or not the account exists.
/// </summary>
public interface IEmailQueue
{
    /// <summary>Returns false if the queue is full (the email is dropped and the caller should log it).</summary>
    bool TryEnqueue(EmailMessage message);
}

/// <summary>Delivers one email (SMTP, a provider API, or a development logger).</summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken ct = default);
}
