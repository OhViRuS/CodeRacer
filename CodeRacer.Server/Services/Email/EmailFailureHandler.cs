using CodeRacer.Server.Models;

namespace CodeRacer.Server.Services.Email;

/// <summary>
/// Runs the <see cref="EmailMessage.OnSendFailed"/> callback of an email that was not delivered.
/// A failing callback is logged and never propagates, so it cannot stop the email worker.
/// </summary>
internal static class EmailFailureHandler
{
    public static async Task RunAsync(EmailMessage message, ILogger logger, CancellationToken cancellationToken)
    {
        if (message.OnSendFailed is null)
        {
            return;
        }

        try
        {
            await message.OnSendFailed(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Cleaning up after a failed email failed.");
        }
        catch (OperationCanceledException)
        {
            // The app is shutting down.
        }
    }
}
