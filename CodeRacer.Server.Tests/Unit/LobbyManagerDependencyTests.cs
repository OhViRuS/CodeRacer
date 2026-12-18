using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using CodeRacer.Server.Models.Multiplayer;
using CodeRacer.Server.Services;
using CodeRacer.Server.Tests.TestDoubles;
using NSubstitute;

namespace CodeRacer.Server.Tests.Unit;

/// <summary>
/// Checks that LobbyManager relies on its injected parts instead of doing their work itself:
/// the lobby code comes from the ID generator and the race scoring from the calculator.
/// </summary>
public class LobbyManagerDependencyTests
{
    private readonly FixedTimeProvider _clock = new();
    private readonly IRaceProgressCalculator _calculator = Substitute.For<IRaceProgressCalculator>();
    private readonly ILobbyIdGenerator _idGenerator = Substitute.For<ILobbyIdGenerator>();

    private LobbyManager CreateManager() => new(_clock, _calculator, _idGenerator);

    private static CodeSnippet Snippet(string code = "abcde") => new()
    {
        Id = Guid.NewGuid(),
        CodeText = code,
        Language = ProgrammingLanguage.CSharp,
        Difficulty = Difficulty.Easy,
        ProgrammingConcept = "Output"
    };

    [Fact]
    public void CreateLobby_UsesTheGeneratedCode()
    {
        _idGenerator.Generate().Returns("TEST01");

        var room = CreateManager().CreateLobby("host", "Alice", null);

        Assert.Equal("TEST01", room.Id);
    }

    [Fact]
    public void CreateLobby_AsksForANewCodeWhenTheGeneratedOneIsTaken()
    {
        _idGenerator.Generate().Returns("SAME01", "SAME01", "OTHER1");
        var manager = CreateManager();

        var first = manager.CreateLobby("host-1", "Alice", null);
        var second = manager.CreateLobby("host-2", "Bob", null);

        Assert.Equal("SAME01", first.Id);
        Assert.Equal("OTHER1", second.Id);
        _idGenerator.Received(3).Generate();
    }

    [Fact]
    public void CreateLobby_GivesUpWhenTheGeneratorKeepsReturningATakenCode()
    {
        _idGenerator.Generate().Returns("SAME01");
        var manager = CreateManager();
        manager.CreateLobby("host-1", "Alice", null);

        var error = Assert.Throws<InvalidOperationException>(() => manager.CreateLobby("host-2", "Bob", null));

        Assert.Contains(LobbyManager.MaxLobbyIdAttempts.ToString(), error.Message);
        // One code for the first lobby, then every attempt for the second.
        _idGenerator.Received(1 + LobbyManager.MaxLobbyIdAttempts).Generate();
        Assert.Null(manager.GetLobbyByConnectionId("host-2"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void CreateLobby_RejectsAnEmptyCode(string? code)
    {
        _idGenerator.Generate().Returns(code!);
        var manager = CreateManager();

        Assert.Throws<InvalidOperationException>(() => manager.CreateLobby("host", "Alice", null));
        Assert.Null(manager.GetLobbyByConnectionId("host"));
    }

    [Fact]
    public void UpdateProgress_StoresWhatTheCalculatorReturns()
    {
        _idGenerator.Generate().Returns("RACE01");
        _calculator
            .Calculate("abcde", "abc", Arg.Any<TimeSpan>())
            .Returns(new RaceProgress(ProgressPercentage: 42, Wpm: 77, IsCompleted: false));
        var manager = CreateManager();
        var room = manager.CreateLobby("host", "Alice", null);
        manager.StartRace(room.Id, "host", Snippet(), out _);

        var result = manager.UpdateProgress("host", "abc");

        Assert.NotNull(result);
        Assert.Equal(42, result.ProgressPercentage);
        Assert.Equal(77, result.Wpm);
        Assert.False(result.IsFinished);
        Assert.Equal(42, room.Players["host"].ProgressPercentage);
    }

    [Fact]
    public void UpdateProgress_PassesTheTimeSinceTheRaceStarted()
    {
        var clock = new ManualTimeProvider(FixedTimeProvider.DefaultNow);
        _idGenerator.Generate().Returns("RACE02");
        _calculator
            .Calculate(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>())
            .Returns(new RaceProgress(100, 50, IsCompleted: true));
        var manager = new LobbyManager(clock, _calculator, _idGenerator);
        var room = manager.CreateLobby("host", "Alice", null);
        manager.StartRace(room.Id, "host", Snippet(), out _);

        clock.Advance(TimeSpan.FromSeconds(12));
        var result = manager.UpdateProgress("host", "abcde");

        _calculator.Received(1).Calculate("abcde", "abcde", TimeSpan.FromSeconds(12));
        Assert.NotNull(result);
        Assert.True(result.IsFinished);
        Assert.True(result.RaceFinished);
    }

    [Fact]
    public void UpdateProgress_DoesNotScoreWhenNoRaceIsRunning()
    {
        _idGenerator.Generate().Returns("WAIT01");
        var manager = CreateManager();
        manager.CreateLobby("host", "Alice", null);

        Assert.Null(manager.UpdateProgress("host", "abc"));
        _calculator.DidNotReceive().Calculate(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>());
    }

    private sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan delta) => _now += delta;
    }
}
