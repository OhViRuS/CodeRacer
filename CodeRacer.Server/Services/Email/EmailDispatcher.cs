using CodeRacer.Server.Interfaces;

namespace CodeRacer.Server.Services.Email;

/// <summary>
/// Background worker that sends the queued emails one by one. A failed email is logged and skipped;
/// it never stops the worker.
/// </summary>
public sealed class EmailDispatcher(
    EmailQueue queue,
    IEmailSender sender,
    ILogger<EmailDispatcher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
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
                catch (Exception exception)
                {
                    // The address and the content are left out of the log on purpose.
                    logger.LogError(exception, "Sending an email failed.");
                    await EmailFailureHandler.RunAsync(message, logger, stoppingToken);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The app is shutting down.
        }
    }
}
