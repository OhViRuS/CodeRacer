using System.Collections.Concurrent;
using CodeRacer.Server.Interfaces;

namespace CodeRacer.Server.Services;

/// <summary>
/// Allows <see cref="MaxMessages"/> messages per connection within any <see cref="Window"/>.
/// Shared by all connections, so each connection's history is only touched while it is locked.
/// </summary>
public sealed class SlidingWindowChatRateLimiter(TimeProvider timeProvider) : IChatRateLimiter
{
    public const int MaxMessages = 5;

    public static readonly TimeSpan Window = TimeSpan.FromSeconds(5);

    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly ConcurrentDictionary<string, Queue<DateTimeOffset>> _sentAt = new();

    public bool TryAcquire(string connectionId)
    {
        var history = _sentAt.GetOrAdd(connectionId, _ => new Queue<DateTimeOffset>());

        lock (history)
        {
            var now = _timeProvider.GetUtcNow();

            while (history.TryPeek(out var oldest) && now - oldest >= Window)
            {
                history.Dequeue();
            }

            if (history.Count >= MaxMessages)
            {
                return false;
            }

            history.Enqueue(now);
            return true;
        }
    }

    public void Remove(string connectionId) => _sentAt.TryRemove(connectionId, out _);
}
