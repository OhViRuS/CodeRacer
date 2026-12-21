using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Settings;
using Microsoft.Extensions.Options;

namespace CodeRacer.Server.Services.Email;

/// <summary>
/// Emails arrive when Brevo or a mail server is configured. In Development they are written to the log
/// instead, link included, so the flow can still be tried there. Anywhere else nothing would arrive.
/// </summary>
public sealed class EmailDeliveryStatus(IOptions<EmailOptions> options, IHostEnvironment environment) : IEmailDeliveryStatus
{
    public bool CanSendEmail { get; } =
        options.Value.DeliveryMode != EmailDeliveryMode.LogOnly || environment.IsDevelopment();
}
