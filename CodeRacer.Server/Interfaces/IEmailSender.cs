using CodeRacer.Server.Models;

namespace CodeRacer.Server.Interfaces;

/// <summary>Delivers one email. Implementations throw when delivery fails.</summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
