using System.Collections.Concurrent;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;

namespace CodeRacer.Server.Tests.TestDoubles;

/// <summary>
/// Keeps the emails the app queues, so tests can read them (and the reset links in them)
/// instead of sending anything.
/// </summary>
public sealed class RecordingEmailQueue : IEmailQueue
{
    private readonly ConcurrentQueue<EmailMessage> _messages = new();

    public IReadOnlyList<EmailMessage> Messages => _messages.ToArray();

    public void Enqueue(EmailMessage message) => _messages.Enqueue(message);

    /// <summary>Gets the token from the reset link in the latest email sent to <paramref name="address"/>.</summary>
    public string LatestResetTokenFor(string address)
    {
        var message = Messages.Last(m => m.To == address && m.Body.Contains("?reset="));
        var start = message.Body.IndexOf("?reset=", StringComparison.Ordinal) + "?reset=".Length;
        var end = message.Body.IndexOfAny(['\r', '\n', ' '], start);
        return Uri.UnescapeDataString(message.Body[start..(end < 0 ? message.Body.Length : end)]);
    }
}
