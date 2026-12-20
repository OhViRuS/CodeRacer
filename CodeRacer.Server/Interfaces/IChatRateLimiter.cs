namespace CodeRacer.Server.Interfaces;

/// <summary>
/// Limits how fast one connection can send chat messages. The HTTP rate limiter does not see them,
/// because they travel over a SignalR connection that is already open.
/// </summary>
public interface IChatRateLimiter
{
    /// <summary>Counts a message and returns true, or returns false when the connection must wait.</summary>
    bool TryAcquire(string connectionId);

    /// <summary>Forgets a connection that has closed.</summary>
    void Remove(string connectionId);
}
