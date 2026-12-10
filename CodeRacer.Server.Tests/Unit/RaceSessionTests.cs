using CodeRacer.Server.Core;
using CodeRacer.Server.Models;

namespace CodeRacer.Server.Tests.Unit;

public class RaceSessionTests
{
    private static CodeSnippet CreateSnippet(string text = "int x = 1;") =>
        new()
        {
            Id = Guid.NewGuid(),
            CodeText = text,
            Language = ProgrammingLanguage.CSharp,
            Difficulty = Difficulty.Easy,
            ProgrammingConcept = "Variables"
        };

    [Fact]
    public void Constructor_NullOrWhitespaceSnippet_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => new RaceSession(null!));
        Assert.Throws<ArgumentException>(() => new RaceSession(CreateSnippet("   ")));
    }

    [Fact]
    public void Constructor_NegativeMaxMistakes_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => new RaceSession(CreateSnippet(), maxMistakesToTrack: -1));
    }

    [Fact]
    public void TypeCharacter_ExactMatch_CompletesRaceWithFullAccuracy()
    {
        var snippet = CreateSnippet("abc");
        var session = new RaceSession(snippet);

        Assert.True(session.TypeCharacter('a'));
        Assert.True(session.TypeCharacter('b'));
        Assert.False(session.IsCompleted);
        Assert.True(session.TypeCharacter('c'));

        Assert.True(session.IsCompleted);
        Assert.Equal(3, session.CurrentPosition);
        Assert.Equal(3, session.TotalKeystrokes);
        Assert.Empty(session.Mistakes);

        var result = session.GetResult();
        Assert.Equal(100.0, result.Accuracy);
        Assert.True(result.CompletionTime >= TimeSpan.Zero);
        Assert.True(result.TypingSpeed >= 0);
    }

    [Fact]
    public void TypeCharacter_WithMistakes_TracksDetailsAndRespectsMaxCap()
    {
        var snippet = CreateSnippet("ab");
        var session = new RaceSession(snippet, enableDetailedTracking: true, maxMistakesToTrack: 1);

        Assert.False(session.TypeCharacter('x'));
        Assert.False(session.TypeCharacter('y'));
        Assert.True(session.TypeCharacter('a'));
        Assert.True(session.TypeCharacter('b'));

        Assert.True(session.IsCompleted);
        Assert.Equal(4, session.TotalKeystrokes);

        var tracked = Assert.Single(session.Mistakes);
        Assert.Equal(0, tracked.PositionIndex);
        Assert.Equal('a', tracked.ExpectedCharacter);
        Assert.Equal('x', tracked.TypedCharacter);

        var result = session.GetResult(includeDetailedStats: true);
        Assert.Equal(50.0, result.Accuracy);
    }

    [Fact]
    public void TypeCharacter_DetailedTrackingDisabled_CountsAccuracyWithoutRecordingMistakeEntries()
    {
        var snippet = CreateSnippet("a");
        var session = new RaceSession(snippet, enableDetailedTracking: false);

        Assert.False(session.TypeCharacter('z'));
        Assert.True(session.TypeCharacter('a'));

        Assert.Empty(session.Mistakes);
        Assert.Equal(50.0, session.GetResult().Accuracy);
    }

    [Fact]
    public void TypeCharacter_AfterCompletion_ReturnsFalseWithoutChangingCounts()
    {
        var session = new RaceSession(CreateSnippet("a"));
        Assert.True(session.TypeCharacter('a'));

        Assert.False(session.TypeCharacter('b'));
        Assert.Equal(1, session.CurrentPosition);
        Assert.Equal(1, session.TotalKeystrokes);
    }

    [Fact]
    public void GetResult_BeforeCompletion_ThrowsInvalidOperationException()
    {
        var session = new RaceSession(CreateSnippet("ab"));
        session.TypeCharacter('a');

        Assert.Throws<InvalidOperationException>(() => session.GetResult());
    }
}
