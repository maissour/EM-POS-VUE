using Service.Application;
using Service.Interface;

namespace Presentation.Email;

/// <summary>Sends the queued emails one by one. A failed email is logged and skipped, never retried forever.</summary>
public sealed class EmailBackgroundService(EmailQueue queue, IEmailSender sender, ILogger<EmailBackgroundService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var message in queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await sender.SendAsync(message, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to send email \"{Subject}\".", message.Subject);
            }
        }
    }
}
