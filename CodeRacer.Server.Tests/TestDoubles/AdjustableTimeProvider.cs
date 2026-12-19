namespace CodeRacer.Server.Tests.TestDoubles;

/// <summary>A clock that moves only when the test moves it, for rules that depend on time passing.</summary>
public sealed class AdjustableTimeProvider : TimeProvider
{
    private DateTimeOffset _now = FixedTimeProvider.DefaultNow;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan time) => _now += time;
}
