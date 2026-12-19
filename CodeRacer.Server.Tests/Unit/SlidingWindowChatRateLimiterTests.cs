using CodeRacer.Server.Services;
using CodeRacer.Server.Tests.TestDoubles;

namespace CodeRacer.Server.Tests.Unit;

public class SlidingWindowChatRateLimiterTests
{
    private readonly AdjustableTimeProvider _clock = new();
    private readonly SlidingWindowChatRateLimiter _limiter;

    public SlidingWindowChatRateLimiterTests()
    {
        _limiter = new SlidingWindowChatRateLimiter(_clock);
    }

    private void UseUpLimit(string connectionId)
    {
        for (var i = 0; i < SlidingWindowChatRateLimiter.MaxMessages; i++)
        {
            Assert.True(_limiter.TryAcquire(connectionId));
        }
    }

    [Fact]
    public void TryAcquire_OverTheLimit_IsRefused()
    {
        UseUpLimit("a");

        Assert.False(_limiter.TryAcquire("a"));
    }

    [Fact]
    public void TryAcquire_CountsEachConnectionSeparately()
    {
        UseUpLimit("a");

        Assert.True(_limiter.TryAcquire("b"));
    }

    [Fact]
    public void TryAcquire_AllowsMessagesAgainOnceTheWindowHasPassed()
    {
        UseUpLimit("a");

        _clock.Advance(SlidingWindowChatRateLimiter.Window - TimeSpan.FromMilliseconds(1));
        Assert.False(_limiter.TryAcquire("a"));

        _clock.Advance(TimeSpan.FromMilliseconds(1));
        UseUpLimit("a");
        Assert.False(_limiter.TryAcquire("a"));
    }

    [Fact]
    public void TryAcquire_FreesOnlyTheMessagesThatLeftTheWindow()
    {
        Assert.True(_limiter.TryAcquire("a"));
        _clock.Advance(TimeSpan.FromSeconds(3));
        for (var i = 1; i < SlidingWindowChatRateLimiter.MaxMessages; i++)
        {
            Assert.True(_limiter.TryAcquire("a"));
        }

        _clock.Advance(TimeSpan.FromSeconds(2));

        Assert.True(_limiter.TryAcquire("a"));
        Assert.False(_limiter.TryAcquire("a"));
    }

    [Fact]
    public void TryAcquire_ConcurrentCalls_NeverExceedTheLimit()
    {
        var accepted = 0;

        Parallel.For(0, 200, _ =>
        {
            if (_limiter.TryAcquire("a"))
            {
                Interlocked.Increment(ref accepted);
            }
        });

        Assert.Equal(SlidingWindowChatRateLimiter.MaxMessages, accepted);
    }

    [Fact]
    public void Remove_ForgetsTheConnection()
    {
        UseUpLimit("a");

        _limiter.Remove("a");

        Assert.True(_limiter.TryAcquire("a"));
    }
}
