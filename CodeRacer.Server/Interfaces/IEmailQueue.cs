using CodeRacer.Server.Models;

namespace CodeRacer.Server.Interfaces;

/// <summary>
/// Hands an email to a background worker and returns at once. Requests that send mail therefore
/// take the same time whether or not a mail was queued, and a slow or failing mail server does
/// not slow down or break the request.
/// </summary>
public interface IEmailQueue
{
    void Enqueue(EmailMessage message);
}
