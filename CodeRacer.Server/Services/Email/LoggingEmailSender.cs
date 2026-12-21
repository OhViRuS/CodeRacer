using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;

namespace CodeRacer.Server.Services.Email;

/// <summary>
/// Used when no email service (Brevo or SMTP) is configured. In development the whole email, including
/// the reset link, is written to the log so the flow can be tried without a mail service. In any other
/// environment the content is NOT logged (anyone who can read the log could take over accounts);
/// only a warning that nothing was sent is written.
/// </summary>
public sealed class LoggingEmailSender(IHostEnvironment environment, ILogger<LoggingEmailSender> logger) : IEmailSender
{
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        if (environment.IsDevelopment())
        {
            logger.LogInformation(
                "Email not sent (no email service configured). To: {To}, subject: {Subject}\n{Body}",
                message.To,
                message.Subject,
                message.Body);
        }
        else
        {
            logger.LogWarning(
                "An email was not sent because no email service is configured. Set Email:ApiKey (Brevo) or Email:Host (SMTP) to enable email.");
        }

        return Task.CompletedTask;
    }
}
