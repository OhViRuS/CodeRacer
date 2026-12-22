using CodeRacer.Server.Models;
using CodeRacer.Server.Models.Multiplayer;
using CodeRacer.Server.Services;
using CodeRacer.Server.Tests.TestDoubles;

namespace CodeRacer.Server.Tests.Unit;

public class LobbyManagerTests
{
    private readonly FixedTimeProvider _clock = new();
    private readonly LobbyManager _lobbyManager;

    public LobbyManagerTests()
    {
        _lobbyManager = LobbyManagerFactory.Create(_clock);
    }

    [Fact]
    public void CreateLobby_CreatesWaitingLobbyWithCallerAsHost()
    {
        var room = _lobbyManager.CreateLobby("host", "Alice", null);
        var lobby = room.ToDto();

        Assert.Equal(RandomLobbyIdGenerator.LobbyIdLength, lobby.Id.Length);
        Assert.Equal(FixedTimeProvider.DefaultNow.UtcDateTime, lobby.CreatedAt);
        Assert.Equal(nameof(LobbyStatus.Waiting), lobby.Status);
        Assert.Equal("host", lobby.HostConnectionId);
        Assert.Equal("Alice", lobby.HostUserName);
        var player = Assert.Single(lobby.Players);
        Assert.True(player.IsHost);
    }

    [Fact]
    public void GetLobby_IgnoresCaseOfTheCode()
    {
        var room = _lobbyManager.CreateLobby("host", "Alice", null);

        Assert.Same(room, _lobbyManager.GetLobby(room.Id.ToLowerInvariant()));
        Assert.Null(_lobbyManager.GetLobby("NOPE00"));
    }

    [Fact]
    public void GetLobbyByConnectionId_FindsOnlyTheConnectionsLobby()
    {
        var room = _lobbyManager.CreateLobby("host", "Alice", null);

        Assert.Same(room, _lobbyManager.GetLobbyByConnectionId("host"));
        Assert.Null(_lobbyManager.GetLobbyByConnectionId("stranger"));
    }

    [Fact]
    public void JoinLobby_WaitingLobby_AddsPlayerAsNonHost()
    {
        var room = _lobbyManager.CreateLobby("host", "Alice", null);

        var result = _lobbyManager.JoinLobby(room.Id, "guest", "Bob", null, out var joined);

        Assert.Equal(JoinLobbyResult.Joined, result);
        Assert.Same(room, joined);
        Assert.Equal(["Alice", "Bob"], room.ToDto().Players.Select(player => player.UserName));
        Assert.False(room.Players["guest"].IsHost);
    }

    [Fact]
    public void JoinLobby_UnknownCode_ReturnsNotFound()
    {
        var result = _lobbyManager.JoinLobby("NOPE00", "guest", "Bob", null, out var room);

        Assert.Equal(JoinLobbyResult.NotFound, result);
        Assert.Null(room);
    }

    [Fact]
    public void JoinLobby_RaceAlreadyStarted_ReturnsAlreadyStarted()
    {
        var room = _lobbyManager.CreateLobby("host", "Alice", null);
        _lobbyManager.StartRace(room.Id, "host", CreateSnippet(), out _);

        var result = _lobbyManager.JoinLobby(room.Id, "guest", "Bob", null, out var joined);

        Assert.Equal(JoinLobbyResult.AlreadyStarted, result);
        Assert.Null(joined);
    }

    [Fact]
    public void JoinLobby_FullLobby_ReturnsFull()
    {
        var room = _lobbyManager.CreateLobby("host", "Alice", null);
        for (var i = 1; i < LobbyRoom.MaxPlayers; i++)
        {
            _lobbyManager.JoinLobby(room.Id, $"guest{i}", $"Player{i}", null, out _);
        }

        var result = _lobbyManager.JoinLobby(room.Id, "late", "Late", null, out var joined);

        Assert.Equal(JoinLobbyResult.Full, result);
        Assert.Null(joined);
        Assert.Equal(LobbyRoom.MaxPlayers, room.Players.Count);
    }

    [Fact]
    public async Task JoinLobby_ManyConnectionsAtOnce_NeverExceedsMaxPlayers()
    {
        var room = _lobbyManager.CreateLobby("host", "Alice", null);

        var results = await Task.WhenAll(Enumerable.Range(0, 50).Select(i =>
            Task.Run(() => _lobbyManager.JoinLobby(room.Id, $"guest{i}", $"Player{i}", null, out _))));

        Assert.Equal(LobbyRoom.MaxPlayers - 1, results.Count(result => result == JoinLobbyResult.Joined));
        Assert.Equal(LobbyRoom.MaxPlayers, room.Players.Count);
    }

    [Fact]
    public void LeaveLobby_NonHostLeaves_KeepsHostAndRemovesPlayer()
    {
        var room = _lobbyManager.CreateLobby("host", "Alice", null);
        _lobbyManager.JoinLobby(room.Id, "guest", "Bob", null, out _);

        var result = _lobbyManager.LeaveLobby("guest");

        Assert.NotNull(result);
        Assert.False(result.RoomClosed);
        Assert.Equal("Bob", result.Player.UserName);
        Assert.Equal("host", room.HostConnectionId);
        Assert.Null(_lobbyManager.GetLobbyByConnectionId("guest"));
    }

    [Fact]
    public void LeaveLobby_HostLeaves_EarliestRemainingPlayerBecomesHost()
    {
        var room = _lobbyManager.CreateLobby("host", "Alice", null);
        _lobbyManager.JoinLobby(room.Id, "second", "Bob", null, out _);
        _lobbyManager.JoinLobby(room.Id, "third", "Carol", null, out _);

        _lobbyManager.LeaveLobby("host");

        var lobby = room.ToDto();
        Assert.Equal("second", lobby.HostConnectionId);
        Assert.Equal("Bob", lobby.HostUserName);
        Assert.True(room.Players["second"].IsHost);
        Assert.False(room.Players["third"].IsHost);
    }

    [Fact]
    public void LeaveLobby_LastPlayerLeaves_ClosesAndRemovesLobby()
    {
        var room = _lobbyManager.CreateLobby("host", "Alice", null);

        var result = _lobbyManager.LeaveLobby("host");

        Assert.NotNull(result);
        Assert.True(result.RoomClosed);
        Assert.True(room.IsClosed);
        Assert.Null(_lobbyManager.GetLobby(room.Id));
    }

    [Fact]
    public void LeaveLobby_ConnectionInNoLobby_ReturnsNull()
    {
        Assert.Null(_lobbyManager.LeaveLobby("stranger"));
    }

    [Fact]
    public void CreateLobby_CallerAlreadyInLobby_LeavesThePreviousLobby()
    {
        var first = _lobbyManager.CreateLobby("host", "Alice", null);
        _lobbyManager.JoinLobby(first.Id, "guest", "Bob", null, out _);

        var second = _lobbyManager.CreateLobby("host", "Alice", null);

        Assert.NotEqual(first.Id, second.Id);
        Assert.False(first.Players.ContainsKey("host"));
        Assert.Equal("guest", first.HostConnectionId);
        Assert.Same(second, _lobbyManager.GetLobbyByConnectionId("host"));
    }

    [Fact]
    public void StartRace_ByHost_SetsSnippetAndResetsProgress()
    {
        var room = _lobbyManager.CreateLobby("host", "Alice", null);
        var snippet = CreateSnippet();

        var result = _lobbyManager.StartRace(room.Id, "host", snippet, out var started);

        Assert.Equal(StartRaceResult.Started, result);
        Assert.Same(room, started);
        Assert.Equal(LobbyStatus.Racing, room.Status);
        Assert.Same(snippet, room.Snippet);
    }

    [Fact]
    public void StartRace_FinishedRace_CanBeRestartedWithProgressReset()
    {
        var room = _lobbyManager.CreateLobby("host", "Alice", null);
        var snippet = CreateSnippet();
        _lobbyManager.StartRace(room.Id, "host", snippet, out _);
        _lobbyManager.UpdateProgress("host", snippet.CodeText);

        var result = _lobbyManager.StartRace(room.Id, "host", CreateSnippet(), out _);

        Assert.Equal(StartRaceResult.Started, result);
        var player = room.Players["host"];
        Assert.Equal(0, player.ProgressPercentage);
        Assert.Equal(0, player.Wpm);
        Assert.False(player.IsFinished);
    }

    [Fact]
    public void StartRace_ByNonHost_ReturnsNotHost()
    {
        var room = _lobbyManager.CreateLobby("host", "Alice", null);
        _lobbyManager.JoinLobby(room.Id, "guest", "Bob", null, out _);

        var result = _lobbyManager.StartRace(room.Id, "guest", CreateSnippet(), out _);

        Assert.Equal(StartRaceResult.NotHost, result);
        Assert.Equal(LobbyStatus.Waiting, room.Status);
    }

    [Fact]
    public void StartRace_WhileRacing_ReturnsAlreadyRacing()
    {
        var room = _lobbyManager.CreateLobby("host", "Alice", null);
        _lobbyManager.StartRace(room.Id, "host", CreateSnippet(), out _);

        Assert.Equal(StartRaceResult.AlreadyRacing, _lobbyManager.StartRace(room.Id, "host", CreateSnippet(), out _));
    }

    [Fact]
    public void StartRace_UnknownLobby_ReturnsNotFound()
    {
        Assert.Equal(StartRaceResult.NotFound, _lobbyManager.StartRace("NOPE00", "host", CreateSnippet(), out var room));
        Assert.Null(room);
    }

    [Fact]
    public void UpdateProgress_PartialTypedText_ComputesProgressAndWpmServerSide()
    {
        var clock = new ManualTimeProvider(FixedTimeProvider.DefaultNow);
        var manager = LobbyManagerFactory.Create(clock);
        var room = manager.CreateLobby("host", "Alice", null);
        var snippet = CreateSnippet("01234567890123456789"); // 20 chars
        manager.StartRace(room.Id, "host", snippet, out _);

        clock.Advance(TimeSpan.FromSeconds(30)); // 0.5 minutes
        var result = manager.UpdateProgress("host", "0123456789"); // 10 matching chars = 50%, (10/5)/0.5 = 4 WPM

        Assert.NotNull(result);
        Assert.Equal(50.0, result.ProgressPercentage);
        Assert.Equal(4.0, result.Wpm);
        Assert.False(result.IsFinished);
        Assert.False(result.RaceFinished);
        Assert.Equal(LobbyStatus.Racing, room.Status);
    }

    [Theory]
    [InlineData("")]
    [InlineData("wrong text")]
    [InlineData("print('hello'")]
    [InlineData("print('hello')extra")]
    public void UpdateProgress_IncompleteOrMismatchedText_NeverMarksPlayerFinished(string typedText)
    {
        var room = _lobbyManager.CreateLobby("host", "Alice", null);
        _lobbyManager.StartRace(room.Id, "host", CreateSnippet(), out _);

        var result = _lobbyManager.UpdateProgress("host", typedText);

        Assert.NotNull(result);
        Assert.False(result.IsFinished);
        Assert.True(result.ProgressPercentage < 100.0);
        Assert.False(result.RaceFinished);
        Assert.Equal(LobbyStatus.Racing, room.Status);
    }

    [Fact]
    public void UpdateProgress_LastPlayerMatchesSnippet_FinishesRaceOnce()
    {
        var room = _lobbyManager.CreateLobby("host", "Alice", null);
        _lobbyManager.JoinLobby(room.Id, "guest", "Bob", null, out _);
        var snippet = CreateSnippet();
        _lobbyManager.StartRace(room.Id, "host", snippet, out _);

        var first = _lobbyManager.UpdateProgress("host", snippet.CodeText);
        var last = _lobbyManager.UpdateProgress("guest", snippet.CodeText);
        var afterFinish = _lobbyManager.UpdateProgress("guest", snippet.CodeText);

        Assert.False(first!.RaceFinished);
        Assert.True(first.IsFinished);
        Assert.Equal(FixedTimeProvider.DefaultNow.UtcDateTime, first.Player.FinishedAt);
        Assert.True(last!.RaceFinished);
        Assert.True(last.IsFinished);
        Assert.Equal(100, last.ProgressPercentage);
        Assert.Null(afterFinish);
        Assert.Equal(LobbyStatus.Finished, room.Status);
    }

    [Fact]
    public void UpdateProgress_WindowsLineEndings_MatchesSnippet()
    {
        var room = _lobbyManager.CreateLobby("host", "Alice", null);
        var snippet = CreateSnippet("line1\r\nline2");
        _lobbyManager.StartRace(room.Id, "host", snippet, out _);

        var result = _lobbyManager.UpdateProgress("host", "line1\nline2");

        Assert.NotNull(result);
        Assert.True(result.IsFinished);
        Assert.True(result.RaceFinished);
        Assert.Equal(100, result.ProgressPercentage);
    }

    [Fact]
    public void UpdateProgress_NullOrOversizedInput_IsIgnored()
    {
        var room = _lobbyManager.CreateLobby("host", "Alice", null);
        _lobbyManager.StartRace(room.Id, "host", CreateSnippet(), out _);

        Assert.Null(_lobbyManager.UpdateProgress("host", null));
        Assert.Null(_lobbyManager.UpdateProgress("host", new string('a', CodeSnippet.MaxCodeTextLength + 1)));
    }

    [Fact]
    public void UpdateProgress_NoRaceRunning_IsIgnored()
    {
        _lobbyManager.CreateLobby("host", "Alice", null);

        Assert.Null(_lobbyManager.UpdateProgress("host", "print('hello')"));
        Assert.Null(_lobbyManager.UpdateProgress("stranger", "print('hello')"));
    }

    [Fact]
    public void LeaveLobby_OnlyUnfinishedPlayerLeaves_FinishesRace()
    {
        var room = _lobbyManager.CreateLobby("host", "Alice", null);
        _lobbyManager.JoinLobby(room.Id, "guest", "Bob", null, out _);
        var snippet = CreateSnippet();
        _lobbyManager.StartRace(room.Id, "host", snippet, out _);
        _lobbyManager.UpdateProgress("host", snippet.CodeText);

        var result = _lobbyManager.LeaveLobby("guest");

        Assert.True(result!.RaceFinished);
        Assert.Equal(LobbyStatus.Finished, room.Status);
    }

    [Fact]
    public void CloseLobby_ByHost_RemovesLobbyAndReturnsItsConnections()
    {
        var room = _lobbyManager.CreateLobby("host", "Alice", null);
        _lobbyManager.JoinLobby(room.Id, "guest", "Bob", null, out _);

        var connectionIds = _lobbyManager.CloseLobby(room.Id, "host");

        Assert.NotNull(connectionIds);
        Assert.Equal(["guest", "host"], connectionIds.Order());
        Assert.Null(_lobbyManager.GetLobby(room.Id));
        Assert.Null(_lobbyManager.GetLobbyByConnectionId("guest"));
        Assert.Equal(JoinLobbyResult.NotFound, _lobbyManager.JoinLobby(room.Id, "late", "Late", null, out _));
    }

    [Fact]
    public void CloseLobby_ByNonHost_ReturnsNullAndKeepsLobby()
    {
        var room = _lobbyManager.CreateLobby("host", "Alice", null);
        _lobbyManager.JoinLobby(room.Id, "guest", "Bob", null, out _);

        Assert.Null(_lobbyManager.CloseLobby(room.Id, "guest"));
        Assert.Same(room, _lobbyManager.GetLobby(room.Id));
    }

    [Fact]
    public void JoinLobby_FailedJoin_KeepsCallerInCurrentLobby()
    {
        var current = _lobbyManager.CreateLobby("host", "Alice", null);
        var racing = _lobbyManager.CreateLobby("other", "Bob", null);
        _lobbyManager.StartRace(racing.Id, "other", CreateSnippet(), out _);

        var wrongCodeResult = _lobbyManager.JoinLobby("NOPE00", "host", "Alice", null, out _, out var left1);
        var racingResult = _lobbyManager.JoinLobby(racing.Id, "host", "Alice", null, out _, out var left2);

        Assert.Equal(JoinLobbyResult.NotFound, wrongCodeResult);
        Assert.Null(left1);
        Assert.Equal(JoinLobbyResult.AlreadyStarted, racingResult);
        Assert.Null(left2);
        Assert.Same(current, _lobbyManager.GetLobbyByConnectionId("host"));
        Assert.True(current.Players.ContainsKey("host"));
    }

    [Fact]
    public void JoinLobby_FinishedLobby_AllowsNewPlayerForRematch()
    {
        var room = _lobbyManager.CreateLobby("host", "Alice", null);
        var snippet = CreateSnippet();
        _lobbyManager.StartRace(room.Id, "host", snippet, out _);
        _lobbyManager.UpdateProgress("host", snippet.CodeText);
        Assert.Equal(LobbyStatus.Finished, room.Status);

        var result = _lobbyManager.JoinLobby(room.Id, "guest", "Bob", null, out var joined);

        Assert.Equal(JoinLobbyResult.Joined, result);
        Assert.Same(room, joined);
        Assert.Equal(2, room.Players.Count);
    }

    [Fact]
    public async Task LeaveLobby_ConcurrentWithCloseLobby_NeverReportsLeaveAfterClose()
    {
        for (var i = 0; i < 2000; i++)
        {
            var room = _lobbyManager.CreateLobby("host", "Alice", null);
            _lobbyManager.JoinLobby(room.Id, "guest", "Bob", null, out _);

            using var barrier = new Barrier(2);
            var leaveTask = Task.Run(() =>
            {
                barrier.SignalAndWait();
                return _lobbyManager.LeaveLobby("guest");
            });
            var closeTask = Task.Run(() =>
            {
                barrier.SignalAndWait();
                return _lobbyManager.CloseLobby(room.Id, "host");
            });

            await Task.WhenAll(leaveTask, closeTask);

            var leaveResult = await leaveTask;
            var closedConnections = await closeTask;

            Assert.NotNull(closedConnections);
            if (closedConnections.Contains("guest"))
            {
                Assert.Null(leaveResult);
            }
            else
            {
                Assert.NotNull(leaveResult);
                Assert.False(leaveResult.RoomClosed);
            }
        }
    }

    [Fact]
    public async Task JoinLobby_ConcurrentWithCloseLobby_NeverLeavesClosedLobbyMapped()
    {
        for (var i = 0; i < 2000; i++)
        {
            var oldRoom = _lobbyManager.CreateLobby("guest", "Bob", null);
            var targetRoom = _lobbyManager.CreateLobby("host", "Alice", null);

            using var barrier = new Barrier(2);
            var joinTask = Task.Run(() =>
            {
                barrier.SignalAndWait();
                return _lobbyManager.JoinLobby(targetRoom.Id, "guest", "Bob", null, out _, out _);
            });
            var closeTask = Task.Run(() =>
            {
                barrier.SignalAndWait();
                var closedConnections = _lobbyManager.CloseLobby(targetRoom.Id, "host");
                var mappedRoomAfterClose = _lobbyManager.GetLobbyByConnectionId("guest");
                return (closedConnections, mappedRoomAfterClose);
            });

            await Task.WhenAll(joinTask, closeTask);

            var joinResult = await joinTask;
            var (closedConnections, mappedRoomAfterClose) = await closeTask;

            Assert.NotNull(closedConnections);
            if (joinResult == JoinLobbyResult.NotFound)
            {
                Assert.DoesNotContain("guest", closedConnections);
                Assert.Same(oldRoom, _lobbyManager.GetLobbyByConnectionId("guest"));
            }
            else
            {
                Assert.Equal(JoinLobbyResult.Joined, joinResult);
                Assert.Contains("guest", closedConnections);
                Assert.Null(mappedRoomAfterClose);
                Assert.Null(_lobbyManager.GetLobbyByConnectionId("guest"));
                Assert.Null(_lobbyManager.GetLobby(oldRoom.Id));
            }
        }
    }

    [Theory]
    [InlineData("Bob", "Bob")]
    [InlineData("Bob", "bob")]
    [InlineData("Bob", "  Bob  ")]
    [InlineData("Bob", "Bob\u200B")]
    [InlineData("Bob", "\uFF22\uFF4F\uFF42")]
    [InlineData("Bob Smith", "Bob  Smith")]
    public void JoinLobby_DuplicateName_ReturnsNameTakenAndLeavesLobbyUnchanged(string existingName, string duplicateName)
    {
        var room = _lobbyManager.CreateLobby("host", "Alice", null);
        Assert.Equal(JoinLobbyResult.Joined, _lobbyManager.JoinLobby(room.Id, "first", existingName, null, out _));

        var result = _lobbyManager.JoinLobby(room.Id, "second", duplicateName, null, out var joined);

        Assert.Equal(JoinLobbyResult.NameTaken, result);
        Assert.Null(joined);
        Assert.Equal(["Alice", existingName], room.ToDto().Players.Select(player => player.UserName));
    }

    [Fact]
    public void JoinLobby_SameSignedInAccountInSecondTab_ReturnsAlreadyInLobby()
    {
        var accountId = Guid.NewGuid();
        var room = _lobbyManager.CreateLobby("tab1", "Alice", accountId);

        var result = _lobbyManager.JoinLobby(room.Id, "tab2", "Alice", accountId, out var joined);

        Assert.Equal(JoinLobbyResult.AlreadyInLobby, result);
        Assert.Null(joined);
        Assert.Single(room.ToDto().Players);
    }

    [Fact]
    public void JoinLobby_UnnamedGuests_AreNumberedSequentially()
    {
        var room = _lobbyManager.CreateLobby("host", GuestAccount.UserName, null);

        Assert.Equal(JoinLobbyResult.Joined, _lobbyManager.JoinLobby(room.Id, "second", GuestAccount.UserName, null, out _));
        Assert.Equal(JoinLobbyResult.Joined, _lobbyManager.JoinLobby(room.Id, "third", "   ", null, out _));

        Assert.Equal(
            [GuestAccount.UserName, $"{GuestAccount.UserName} 2", $"{GuestAccount.UserName} 3"],
            room.ToDto().Players.Select(player => player.UserName));
    }

    [Fact]
    public void JoinLobby_UnnamedGuest_SkipsNumbersAlreadyTaken()
    {
        var room = _lobbyManager.CreateLobby("host", "Alice", null);
        Assert.Equal(JoinLobbyResult.Joined, _lobbyManager.JoinLobby(room.Id, "named", "Guest 2", null, out _));
        Assert.Equal(JoinLobbyResult.Joined, _lobbyManager.JoinLobby(room.Id, "g1", GuestAccount.UserName, null, out _));
        Assert.Equal(JoinLobbyResult.Joined, _lobbyManager.JoinLobby(room.Id, "g2", GuestAccount.UserName, null, out _));

        Assert.Equal(
            ["Alice", "Guest 2", GuestAccount.UserName, $"{GuestAccount.UserName} 3"],
            room.ToDto().Players.Select(player => player.UserName));
    }

    [Fact]
    public void JoinLobby_NameTaken_KeepsCallerInPreviousLobby()
    {
        var first = _lobbyManager.CreateLobby("caller", "Bob", null);
        var second = _lobbyManager.CreateLobby("otherHost", "Bob", null);

        var result = _lobbyManager.JoinLobby(second.Id, "caller", "bob", null, out var joined, out var left);

        Assert.Equal(JoinLobbyResult.NameTaken, result);
        Assert.Null(joined);
        Assert.Null(left);
        Assert.Same(first, _lobbyManager.GetLobbyByConnectionId("caller"));
    }

    private static CodeSnippet CreateSnippet(string codeText = "print('hello')") => new()
    {
        Id = Guid.NewGuid(),
        CodeText = codeText,
        Language = ProgrammingLanguage.Python,
        Difficulty = Difficulty.Easy,
        ProgrammingConcept = "Output"
    };

    private sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan delta) => _now += delta;
    }
}
