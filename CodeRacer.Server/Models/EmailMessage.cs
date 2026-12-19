namespace CodeRacer.Server.Models;

/// <summary>
/// A plain-text email to send. <paramref name="OnSendFailed"/> is optional: it runs when the email
/// could not be sent (or was dropped), so the sender of the message can undo what depended on it.
/// </summary>
public sealed record EmailMessage(
    string To,
    string Subject,
    string Body,
    Func<CancellationToken, Task>? OnSendFailed = null);
