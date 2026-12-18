using System.Diagnostics.Metrics;
using CodeRacer.Server.Models;
using CodeRacer.Server.Models.Multiplayer;
using CodeRacer.Server.Services;
using CodeRacer.Server.Tests.TestDoubles;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;

namespace CodeRacer.Server.Tests.Unit;

/// <summary>
/// The decorator records lobby and race metrics at the right moments, and only then, while the real
/// <see cref="LobbyManager"/> it wraps does the work. Each test reads its own meter factory,
/// so parallel tests never mix measurements.
/// </summary>
public class LobbyManagerMetricsDecoratorTests
{
    private readonly IMeterFactory _meterFactory = TestMetrics.CreateMeterFactory();
    private readonly LobbyManagerMetricsDecorator _lobbyManager;

    public LobbyManagerMetricsDecoratorTests()
    {
        _lobbyManager = new LobbyManagerMetricsDecorator(
            LobbyManagerFactory.Create(new FixedTimeProvider()),
            new CodeRacerMetrics(_meterFactory));
    }

    [Fact]
    public void CreateLobby_ReturnsTheWrappedManagersLobbyAndCountsItActive()
    {
        using var activeLobbies = Collect<int>("coderacer.lobbies.active");

        var room = _lobbyManager.CreateLobby("host", "Alice", null);

        Assert.Same(room, _lobbyManager.GetLobby(room.Id));
        Assert.Same(room, _lobbyManager.GetLobbyByConnectionId("host"));
        Assert.Equal([1], Values(activeLobbies));
    }

    [Fact]
    public void CreateLobby_WhileAloneInAnotherLobby_CountsThePreviousLobbyAsClosed()
    {
        using var activeLobbies = Collect<int>("coderacer.lobbies.active");
        var first = _lobbyManager.CreateLobby("host", "Alice", null);

        var second = _lobbyManager.CreateLobby("host", "Alice", null);

        Assert.Null(_lobbyManager.GetLobby(first.Id));
        Assert.NotNull(_lobbyManager.GetLobby(second.Id));
        Assert.Equal([1, -1, 1], Values(activeLobbies));
    }

    [Fact]
    public void LastPlayerLeaves_CountsTheLobbyAsClosed()
    {
        using var activeLobbies = Collect<int>("coderacer.lobbies.active");
        _lobbyManager.CreateLobby("host", "Alice", null);

        var result = _lobbyManager.LeaveLobby("host");

        Assert.NotNull(result);
        Assert.True(result.RoomClosed);
        Assert.Equal([1, -1], Values(activeLobbies));
    }

    [Fact]
    public void PlayerLeavesNonEmptyLobby_KeepsTheLobbyActive()
    {
        using var activeLobbies = Collect<int>("coderacer.lobbies.active");
        var room = _lobbyManager.CreateLobby("host", "Alice", null);
        _lobbyManager.JoinLobby(room.Id, "guest", "Bob", null, out _);

        _lobbyManager.LeaveLobby("guest");

        Assert.Equal([1], Values(activeLobbies));
    }

    [Fact]
    public void JoinLobby_LeavingAPreviousLobbyAlone_CountsItAsClosed()
    {
        using var activeLobbies = Collect<int>("coderacer.lobbies.active");
        var target = _lobbyManager.CreateLobby("host", "Alice", null);
        _lobbyManager.CreateLobby("guest", "Bob", null);

        var result = _lobbyManager.JoinLobby(target.Id, "guest", "Bob", null, out var room);

        Assert.Equal(JoinLobbyResult.Joined, result);
        Assert.Same(target, room);
        Assert.Equal([1, 1, -1], Values(activeLobbies));
    }

    [Fact]
    public void HostClosesLobby_CountsTheLobbyAsClosedOnce()
    {
        using var activeLobbies = Collect<int>("coderacer.lobbies.active");
        var room = _lobbyManager.CreateLobby("host", "Alice", null);

        Assert.NotNull(_lobbyManager.CloseLobby(room.Id, "host"));
        Assert.Null(_lobbyManager.CloseLobby(room.Id, "host")); // already closed: not counted again

        Assert.Equal([1, -1], Values(activeLobbies));
    }

    [Fact]
    public void StartRace_CountsTheRaceWithItsLanguage()
    {
        using var racesStarted = Collect<long>("coderacer.races.started");
        var room = _lobbyManager.CreateLobby("host", "Alice", null);

        var result = _lobbyManager.StartRace(room.Id, "host", CreateSnippet(), out _);

        Assert.Equal(StartRaceResult.Started, result);
        var measurement = Assert.Single(racesStarted.GetMeasurementSnapshot());
        Assert.Equal(1, measurement.Value);
        Assert.Equal(nameof(ProgrammingLanguage.Python), measurement.Tags["language"]);
    }

    [Fact]
    public void StartRace_ByNonHost_CountsNothing()
    {
        using var racesStarted = Collect<long>("coderacer.races.started");
        var room = _lobbyManager.CreateLobby("host", "Alice", null);
        _lobbyManager.JoinLobby(room.Id, "guest", "Bob", null, out _);

        var result = _lobbyManager.StartRace(room.Id, "guest", CreateSnippet(), out _);

        Assert.Equal(StartRaceResult.NotHost, result);
        Assert.Empty(racesStarted.GetMeasurementSnapshot());
    }

    [Fact]
    public void UpdateProgress_CountsTheRaceFinishedOnlyWhenEveryPlayerCompletes()
    {
        using var racesFinished = Collect<long>("coderacer.races.finished");
        var room = _lobbyManager.CreateLobby("host", "Alice", null);
        _lobbyManager.JoinLobby(room.Id, "guest", "Bob", null, out _);
        var snippet = CreateSnippet();
        _lobbyManager.StartRace(room.Id, "host", snippet, out _);

        _lobbyManager.UpdateProgress("host", snippet.CodeText);
        Assert.Empty(racesFinished.GetMeasurementSnapshot());

        var result = _lobbyManager.UpdateProgress("guest", snippet.CodeText);
        Assert.True(result?.RaceFinished);
        Assert.Equal([1L], Values(racesFinished));
    }

    [Fact]
    public void LastUnfinishedPlayerLeaves_CountsTheRaceAsFinished()
    {
        using var racesFinished = Collect<long>("coderacer.races.finished");
        var room = _lobbyManager.CreateLobby("host", "Alice", null);
        _lobbyManager.JoinLobby(room.Id, "guest", "Bob", null, out _);
        var snippet = CreateSnippet();
        _lobbyManager.StartRace(room.Id, "host", snippet, out _);
        _lobbyManager.UpdateProgress("host", snippet.CodeText);

        _lobbyManager.LeaveLobby("guest");

        Assert.Equal([1L], Values(racesFinished));
    }

    private MetricCollector<T> Collect<T>(string instrumentName)
        where T : struct =>
        new(_meterFactory, CodeRacerMetrics.MeterName, instrumentName);

    private static T[] Values<T>(MetricCollector<T> collector)
        where T : struct =>
        collector.GetMeasurementSnapshot().Select(measurement => measurement.Value).ToArray();

    private static CodeSnippet CreateSnippet() =>
        new()
        {
            Id = Guid.NewGuid(),
            CodeText = "print('hi')",
            Language = ProgrammingLanguage.Python,
            Difficulty = Difficulty.Easy,
            ProgrammingConcept = "Output"
        };
}
