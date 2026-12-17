using CodeRacer.Server.Services;

namespace CodeRacer.Server.Tests.Unit;

public class RaceProgressCalculatorTests
{
    private readonly RaceProgressCalculator _calculator = new();

    [Fact]
    public void Calculate_PartialText_GivesShareTypedAndWpm()
    {
        // 10 of 20 characters in 30 seconds: 50%, (10 / 5) words / 0.5 minutes = 4 WPM.
        var progress = _calculator.Calculate("01234567890123456789", "0123456789", TimeSpan.FromSeconds(30));

        Assert.Equal(50.0, progress.ProgressPercentage);
        Assert.Equal(4.0, progress.Wpm);
        Assert.False(progress.IsCompleted);
    }

    [Fact]
    public void Calculate_FullText_IsCompletedAt100Percent()
    {
        var progress = _calculator.Calculate("abcde", "abcde", TimeSpan.FromSeconds(6));

        Assert.True(progress.IsCompleted);
        Assert.Equal(100.0, progress.ProgressPercentage);
        Assert.Equal(10.0, progress.Wpm);
    }

    [Fact]
    public void Calculate_CountsOnlyTheCorrectStart()
    {
        // Only "ab" matches; everything after the first wrong character does not count.
        var progress = _calculator.Calculate("abcdefghij", "abXdefghij", TimeSpan.FromMinutes(1));

        Assert.Equal(20.0, progress.ProgressPercentage);
        Assert.False(progress.IsCompleted);
    }

    [Fact]
    public void Calculate_NeverShows100PercentBeforeTheEnd()
    {
        var snippet = new string('a', 2000);
        var typed = new string('a', 1999);

        var progress = _calculator.Calculate(snippet, typed, TimeSpan.FromMinutes(1));

        Assert.Equal(RaceProgressCalculator.MaxUnfinishedProgress, progress.ProgressPercentage);
        Assert.False(progress.IsCompleted);
    }

    [Fact]
    public void Calculate_ExtraTextAfterTheSnippetIsNotCompleted()
    {
        var progress = _calculator.Calculate("abc", "abcd", TimeSpan.FromSeconds(10));

        Assert.False(progress.IsCompleted);
        Assert.Equal(RaceProgressCalculator.MaxUnfinishedProgress, progress.ProgressPercentage);
    }

    [Fact]
    public void Calculate_TreatsWindowsLineEndingsLikeNewlines()
    {
        var progress = _calculator.Calculate("a\r\nb", "a\nb", TimeSpan.FromSeconds(1));

        Assert.True(progress.IsCompleted);
    }

    [Fact]
    public void Calculate_CapsWpmAtTheLimitTheServerAccepts()
    {
        var progress = _calculator.Calculate("abcdefghij", "abcdefghij", TimeSpan.FromMilliseconds(1));

        Assert.Equal(RaceProgressCalculator.MaxWpm, progress.Wpm);
    }

    [Fact]
    public void Calculate_ZeroElapsedTimeGivesZeroWpm()
    {
        var progress = _calculator.Calculate("abc", "ab", TimeSpan.Zero);

        Assert.Equal(0, progress.Wpm);
    }

    [Fact]
    public void Calculate_RejectsAnEmptySnippetOrMissingText()
    {
        Assert.Throws<ArgumentException>(() => _calculator.Calculate("", "a", TimeSpan.FromSeconds(1)));
        Assert.Throws<ArgumentNullException>(() => _calculator.Calculate("abc", null!, TimeSpan.FromSeconds(1)));
    }
}
