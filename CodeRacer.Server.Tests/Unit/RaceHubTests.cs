using System.Security.Claims;
using CodeRacer.Server.Dtos;
using CodeRacer.Server.Exceptions;
using CodeRacer.Server.Hubs;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using CodeRacer.Server.Models.Multiplayer;
using CodeRacer.Server.Services;
using CodeRacer.Server.Tests.TestDoubles;
using Microsoft.AspNetCore.SignalR;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace CodeRacer.Server.Tests.Unit;

public class RaceHubTests
{
    private readonly FixedTimeProvider _clock = new();
    private readonly ILobbyManager _lobbyManager;
    private readonly ICodeSnippetProvider _snippetProvider = Substitute.For<ICodeSnippetProvider>();
    private readonly IPlayerIdentityResolver _playerIdentityResolver = Substitute.For<IPlayerIdentityResolver>();
    private readonly ILobbyChat _lobbyChat = Substitute.For<ILobbyChat>();
    private readonly IHubCallerClients _clients = Substitute.For<IHubCallerClients>();
    private readonly IClientProxy _groupProxy = Substitute.For<IClientProxy>();
    private readonly IClientProxy _othersInGroupProxy = Substitute.For<IClientProxy>();
    private readonly IGroupManager _groups = Substitute.For<IGroupManager>();

    public RaceHubTests()
    {
        _lobbyManager = LobbyManagerFactory.Create(_clock);
        _clients.Group(Arg.Any<string>()).Returns(_groupProxy);
        _clients.OthersInGroup(Arg.Any<string>()).Returns(_othersInGroupProxy);

        // The resolver has tests of its own; here every guest simply keeps the name they asked for.
        _playerIdentityResolver.ResolveAsync(Arg.Any<ClaimsPrincipal?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(call => new PlayerIdentity(call.ArgAt<string?>(1)?.Trim() ?? "Guest", null));
    }

    [Fact]
    public async Task CreateLobby_ValidUserName_CreatesLobbyAndAddsCallerToGroup()
    {
        using var hub = CreateHub("host-1");

        var lobby = await hub.CreateLobby("  Alice  ");

        Assert.Equal("Alice", lobby.HostUserName);
        Assert.Equal("host-1", lobby.HostConnectionId);
        await _groups.Received(1).AddToGroupAsync("host-1", lobby.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateLobby_UsesTheIdentityTheResolverGives()
    {
        var userId = Guid.NewGuid();
        var principal = CreateAuthenticatedPrincipal("RealAlice", userId);
        _playerIdentityResolver.ResolveAsync(principal, "FakeBob", Arg.Any<CancellationToken>())
            .Returns(new PlayerIdentity("RealAlice", userId));
        using var hub = CreateHub("host-1", user: principal);

        var lobby = await hub.CreateLobby("FakeBob");

        Assert.Equal("RealAlice", lobby.HostUserName);
        Assert.Equal(userId, Assert.Single(lobby.Players).UserId);
    }

    [Fact]
    public async Task JoinLobby_AuthenticatedAndGuestPlayers_SetsUserIdOnlyForAuthenticatedPlayer()
    {
        var hostId = Guid.NewGuid();
        var host = CreateAuthenticatedPrincipal("Alice", hostId);
        _playerIdentityResolver.ResolveAsync(host, Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(new PlayerIdentity("Alice", hostId));
        using var hostHub = CreateHub("host-1", user: host);
        var created = await hostHub.CreateLobby("Alice");

        using var guestHub = CreateHub("guest-1");
        var joined = await guestHub.JoinLobby(created.Id, "GuestBob");

        Assert.Equal(hostId, joined.Players.Single(p => p.ConnectionId == "host-1").UserId);
        Assert.Null(joined.Players.Single(p => p.ConnectionId == "guest-1").UserId);
    }

    [Fact]
    public async Task CreateLobby_RejectedName_TellsThePlayerWhyAndCreatesNoLobby()
    {
        _playerIdentityResolver.ResolveAsync(Arg.Any<ClaimsPrincipal?>(), "Alice", Arg.Any<CancellationToken>())
            .ThrowsAsync(new PlayerNameRejectedException("Name taken."));
        using var hub = CreateHub("host-1");

        var exception = await Assert.ThrowsAsync<HubException>(() => hub.CreateLobby("Alice"));

        Assert.Equal("Name taken.", exception.Message);
        Assert.Null(_lobbyManager.GetLobbyByConnectionId("host-1"));
    }

    [Fact]
    public async Task CreateLobby_WhenCallerDisconnectsMidCall_CleansUpGhostPlayer()
    {
        using var cts = new CancellationTokenSource();
        _groups.When(g => g.AddToGroupAsync("host-1", Arg.Any<string>(), Arg.Any<CancellationToken>()))
            .Do(_ => cts.Cancel());
        using var hub = CreateHub("host-1", cts.Token);

        await Assert.ThrowsAsync<OperationCanceledException>(() => hub.CreateLobby("Alice"));

        Assert.Null(_lobbyManager.GetLobbyByConnectionId("host-1"));
    }

    [Fact]
    public async Task JoinLobby_ExistingWaitingLobby_AddsToGroupAndNotifiesOthers()
    {
        using var hostHub = CreateHub("host-1");
        var created = await hostHub.CreateLobby("Alice");

        using var guestHub = CreateHub("guest-1");
        var joined = await guestHub.JoinLobby($" {created.Id.ToLowerInvariant()} ", "Bob");

        Assert.Equal(2, joined.Players.Count);
        await _groups.Received(1).AddToGroupAsync("guest-1", created.Id, Arg.Any<CancellationToken>());
        await _othersInGroupProxy.Received(1).SendCoreAsync(
            RaceHubEvents.LobbyUpdated,
            Arg.Is<object?[]>(args => args.Length == 1 && args[0] is LobbyRoomDto),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task JoinLobby_NonExistentLobby_ThrowsHubException()
    {
        using var guestHub = CreateHub("guest-1");

        var ex = await Assert.ThrowsAsync<HubException>(() => guestHub.JoinLobby("NOPE00", "Bob"));
        Assert.Contains("not found", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task JoinLobby_WhenCallerDisconnectsMidCall_CleansUpGhostPlayer()
    {
        using var hostHub = CreateHub("host-1");
        var created = await hostHub.CreateLobby("Alice");

        using var cts = new CancellationTokenSource();
        _groups.When(g => g.AddToGroupAsync("guest-1", created.Id, Arg.Any<CancellationToken>()))
            .Do(_ => cts.Cancel());
        using var guestHub = CreateHub("guest-1", cts.Token);

        await Assert.ThrowsAsync<OperationCanceledException>(() => guestHub.JoinLobby(created.Id, "Bob"));

        Assert.Null(_lobbyManager.GetLobbyByConnectionId("guest-1"));
        Assert.Single(_lobbyManager.GetLobby(created.Id)!.Players);
    }

    [Fact]
    public async Task JoinLobby_WhenLobbyClosedBeforeResponseBuilt_ThrowsHubException()
    {
        using var host1Hub = CreateHub("host-1");
        var first = await host1Hub.CreateLobby("Alice");
        using var host2Hub = CreateHub("host-2");
        var second = await host2Hub.CreateLobby("Carol");
        using var guestHub = CreateHub("guest-1");
        await guestHub.JoinLobby(first.Id, "Bob");

        // When guest leaves the first lobby during the switch to the second, host-2 closes the second lobby.
        _groups.When(g => g.RemoveFromGroupAsync("guest-1", first.Id, Arg.Any<CancellationToken>()))
            .Do(_ => _lobbyManager.CloseLobby(second.Id, "host-2"));

        await Assert.ThrowsAsync<HubException>(() => guestHub.JoinLobby(second.Id, "Bob"));
    }

    [Fact]
    public async Task StartGame_ByHost_SendsGameStartedWithSnippetToEveryPlayer()
    {
        using var hostHub = CreateHub("host-1");
        var created = await hostHub.CreateLobby("Alice");
        using var guestHub = CreateHub("guest-1");
        await guestHub.JoinLobby(created.Id, "Bob");
        var playersProxy = Substitute.For<IClientProxy>();
        _clients.Clients(Arg.Is<IReadOnlyList<string>>(ids => ids.Order().SequenceEqual(new[] { "guest-1", "host-1" })))
            .Returns(playersProxy);
        var snippet = new CodeSnippet
        {
            Id = Guid.NewGuid(),
            CodeText = "print(1)",
            Language = ProgrammingLanguage.Python,
            Difficulty = Difficulty.Easy,
            ProgrammingConcept = "Basics"
        };
        _snippetProvider.GetByIdAsync(snippet.Id, Arg.Any<CancellationToken>()).Returns(snippet);

        await hostHub.StartGame(created.Id, snippet.Id);

        await playersProxy.Received(1).SendCoreAsync(
            RaceHubEvents.GameStarted,
            Arg.Is<object?[]>(args =>
                args.Length == 1 &&
                args[0] is GameStartedDto &&
                ((GameStartedDto)args[0]!).Snippet.Id == snippet.Id),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task StartGame_ByNonHost_ThrowsHubExceptionWithoutQueryingSnippets()
    {
        using var hostHub = CreateHub("host-1");
        var created = await hostHub.CreateLobby("Alice");

        using var guestHub = CreateHub("guest-1");
        await guestHub.JoinLobby(created.Id, "Bob");

        var snippetId = Guid.NewGuid();

        await Assert.ThrowsAsync<HubException>(() =>
            guestHub.StartGame(created.Id, snippetId));

        await _snippetProvider
            .DidNotReceiveWithAnyArgs()
            .GetByIdAsync(default, default);
    }

    [Fact]
    public async Task StartGame_SnippetNotFound_ThrowsHubException()
    {
        using var hostHub = CreateHub("host-1");
        var created = await hostHub.CreateLobby("Alice");
        var snippetId = Guid.NewGuid();

        _snippetProvider
            .GetByIdAsync(
                snippetId,
                Arg.Any<CancellationToken>())
            .Returns((CodeSnippet?)null);

        await Assert.ThrowsAsync<HubException>(() =>
            hostHub.StartGame(created.Id, snippetId));
    }

    [Fact]
    public async Task UpdateProgress_PlayerFinishes_BroadcastsProgressAndGameFinished()
    {
        using var hostHub = CreateHub("host-1");
        var created = await hostHub.CreateLobby("Alice");
        var snippet = new CodeSnippet
        {
            Id = Guid.NewGuid(),
            CodeText = "print(1)",
            Language = ProgrammingLanguage.Python,
            Difficulty = Difficulty.Easy,
            ProgrammingConcept = "Basics"
        };
        _snippetProvider.GetByIdAsync(snippet.Id, Arg.Any<CancellationToken>()).Returns(snippet);

        await hostHub.StartGame(created.Id, snippet.Id);

        await hostHub.UpdateProgress(snippet.CodeText);

        await _groupProxy.Received(1).SendCoreAsync(
            RaceHubEvents.PlayerProgressUpdated,
            Arg.Is<object?[]>(args => args.Length == 1
                && args[0] is PlayerProgressDto
                && ((PlayerProgressDto)args[0]!).ProgressPercentage == 100
                && ((PlayerProgressDto)args[0]!).IsFinished),
            Arg.Any<CancellationToken>());
        await _groupProxy.Received(1).SendCoreAsync(
            RaceHubEvents.GameFinished,
            Arg.Is<object?[]>(args => args.Length == 1 && args[0] is LobbyRoomDto),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateProgress_IncompleteText_BroadcastsPartialProgressWithoutFinishingRace()
    {
        using var hostHub = CreateHub("host-1");
        var created = await hostHub.CreateLobby("Alice");
        var snippet = new CodeSnippet
        {
            Id = Guid.NewGuid(),
            CodeText = "print(1)",
            Language = ProgrammingLanguage.Python,
            Difficulty = Difficulty.Easy,
            ProgrammingConcept = "Basics"
        };
        _snippetProvider
            .GetByIdAsync(snippet.Id, Arg.Any<CancellationToken>()).Returns(snippet);

        await hostHub.StartGame(created.Id, snippet.Id);

        await hostHub.UpdateProgress("print(");

        await _groupProxy.Received(1).SendCoreAsync(
            RaceHubEvents.PlayerProgressUpdated,
            Arg.Is<object?[]>(args => args.Length == 1
                && args[0] is PlayerProgressDto
                && ((PlayerProgressDto)args[0]!).ProgressPercentage == 75
                && !((PlayerProgressDto)args[0]!).IsFinished),
            Arg.Any<CancellationToken>());
        await _groupProxy.DidNotReceive().SendCoreAsync(
            RaceHubEvents.GameFinished,
            Arg.Any<object?[]>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LeaveLobby_WithRemainingPlayers_BroadcastsPlayerLeft()
    {
        using var hostHub = CreateHub("host-1");
        var created = await hostHub.CreateLobby("Alice");
        using var guestHub = CreateHub("guest-1");
        await guestHub.JoinLobby(created.Id, "Bob");

        await guestHub.LeaveLobby();

        await _groups.Received(1).RemoveFromGroupAsync("guest-1", created.Id, Arg.Any<CancellationToken>());
        await _groupProxy.Received(1).SendCoreAsync(
            RaceHubEvents.PlayerLeft,
            Arg.Is<object?[]>(args => args.Length == 1 && args[0] is PlayerLeftDto),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CloseLobby_ByHost_BroadcastsLobbyClosedAndRemovesAllFromGroup()
    {
        using var hostHub = CreateHub("host-1");
        var created = await hostHub.CreateLobby("Alice");
        using var guestHub = CreateHub("guest-1");
        await guestHub.JoinLobby(created.Id, "Bob");

        await hostHub.CloseLobby(created.Id);

        await _groupProxy.Received(1).SendCoreAsync(
            RaceHubEvents.LobbyClosed,
            Arg.Is<object?[]>(args => args.Length == 1 && Equals(args[0], created.Id)),
            Arg.Any<CancellationToken>());
        await _groups.Received(1).RemoveFromGroupAsync("host-1", created.Id, Arg.Any<CancellationToken>());
        await _groups.Received(1).RemoveFromGroupAsync("guest-1", created.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateLobby_WhileInExistingLobby_RemovesFromOldGroupAndNotifiesOldLobby()
    {
        using var hostHub = CreateHub("host-1");
        var first = await hostHub.CreateLobby("Alice");
        using var guestHub = CreateHub("guest-1");
        await guestHub.JoinLobby(first.Id, "Bob");

        var second = await guestHub.CreateLobby("Bob");

        Assert.NotEqual(first.Id, second.Id);
        await _groups.Received(1).RemoveFromGroupAsync("guest-1", first.Id, Arg.Any<CancellationToken>());
        await _groupProxy.Received(1).SendCoreAsync(
            RaceHubEvents.PlayerLeft,
            Arg.Is<object?[]>(args => args.Length == 1 && args[0] is PlayerLeftDto && ((PlayerLeftDto)args[0]!).ConnectionId == "guest-1"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task JoinLobby_WhileInExistingLobby_RemovesFromOldGroupAndNotifiesOldLobby()
    {
        using var host1Hub = CreateHub("host-1");
        var first = await host1Hub.CreateLobby("Alice");
        using var host2Hub = CreateHub("host-2");
        var second = await host2Hub.CreateLobby("Carol");
        using var guestHub = CreateHub("guest-1");
        await guestHub.JoinLobby(first.Id, "Bob");

        await guestHub.JoinLobby(second.Id, "Bob");

        await _groups.Received(1).RemoveFromGroupAsync("guest-1", first.Id, Arg.Any<CancellationToken>());
        await _groupProxy.Received(1).SendCoreAsync(
            RaceHubEvents.PlayerLeft,
            Arg.Is<object?[]>(args => args.Length == 1 && args[0] is PlayerLeftDto && ((PlayerLeftDto)args[0]!).Lobby.Id == first.Id),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task JoinLobby_WhenTargetFails_DoesNotLeaveCurrentLobby()
    {
        using var hostHub = CreateHub("host-1");
        var first = await hostHub.CreateLobby("Alice");
        using var guestHub = CreateHub("guest-1");
        await guestHub.JoinLobby(first.Id, "Bob");

        await Assert.ThrowsAsync<HubException>(() => guestHub.JoinLobby("NOPE00", "Bob"));

        await _groups.DidNotReceive().RemoveFromGroupAsync("guest-1", first.Id, Arg.Any<CancellationToken>());
        Assert.Equal(2, _lobbyManager.GetLobby(first.Id)!.Players.Count);
    }

    // A refused player must never be in the lobby's SignalR group, not even for a moment, or they would
    // receive its events.
    [Fact]
    public async Task JoinLobby_Refused_NeverJoinsTheLobbysGroup()
    {
        using var hostHub = CreateHub("host-1");
        var lobby = await hostHub.CreateLobby("Alice");
        for (var i = 1; i < LobbyRoom.MaxPlayers; i++)
        {
            using var playerHub = CreateHub($"player-{i}");
            await playerHub.JoinLobby(lobby.Id, $"Player{i}");
        }

        using var lateHub = CreateHub("late");
        await Assert.ThrowsAsync<HubException>(() => lateHub.JoinLobby(lobby.Id, "Late"));

        await _groups.DidNotReceive().AddToGroupAsync("late", Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateProgress_WhenCallerConnectionAborted_StillBroadcastsWithNoneToken()
    {
        using var cts = new CancellationTokenSource();
        using var hostHub = CreateHub("host-1", cts.Token);
        var created = await hostHub.CreateLobby("Alice");
        var snippet = new CodeSnippet
        {
            Id = Guid.NewGuid(),
            CodeText = "print(1)",
            Language = ProgrammingLanguage.Python,
            Difficulty = Difficulty.Easy,
            ProgrammingConcept = "Basics"
        };
        _snippetProvider.GetByIdAsync(snippet.Id, Arg.Any<CancellationToken>()).Returns(snippet);

        await hostHub.StartGame(created.Id, snippet.Id);

        cts.Cancel();
        await hostHub.UpdateProgress(snippet.CodeText);

        await _groupProxy.Received(1).SendCoreAsync(
            RaceHubEvents.PlayerProgressUpdated,
            Arg.Is<object?[]>(args => args.Length == 1 && args[0] is PlayerProgressDto),
            CancellationToken.None);
        await _groupProxy.Received(1).SendCoreAsync(
            RaceHubEvents.GameFinished,
            Arg.Is<object?[]>(args => args.Length == 1 && args[0] is LobbyRoomDto),
            CancellationToken.None);
    }

    [Fact]
    public async Task SendChatMessage_AcceptedMessage_IsSentToItsRecipients()
    {
        var message = new ChatMessageDto(Guid.NewGuid(), "ABC123", "guest-1", "Bob", "Hi!", "Hi!", _clock.GetUtcNow().UtcDateTime);
        IReadOnlyList<string> recipients = ["host-1", "guest-1"];
        var recipientsProxy = Substitute.For<IClientProxy>();
        _clients.Clients(recipients).Returns(recipientsProxy);
        _lobbyChat.CreateMessage("guest-1", "Hi!")
            .Returns(new SendChatMessageResult(SendChatMessageStatus.Sent, message, recipients));
        using var hub = CreateHub("guest-1");

        await hub.SendChatMessage("Hi!");

        await recipientsProxy.Received(1).SendCoreAsync(
            RaceHubEvents.ChatMessageReceived,
            Arg.Is<object?[]>(args => args.Length == 1 && Equals(args[0], message)),
            CancellationToken.None);
    }

    [Theory]
    [InlineData(SendChatMessageStatus.NotInLobby, "You are not in a lobby.")]
    [InlineData(SendChatMessageStatus.Empty, "The message cannot be empty.")]
    [InlineData(SendChatMessageStatus.TooLong, "The message must be at most 200 characters.")]
    [InlineData(SendChatMessageStatus.TooManyMessages, "You are sending messages too fast. Wait a few seconds.")]
    public async Task SendChatMessage_RejectedMessage_TellsOnlyTheSender(SendChatMessageStatus status, string expected)
    {
        _lobbyChat.CreateMessage("guest-1", Arg.Any<string?>()).Returns(new SendChatMessageResult(status));
        using var hub = CreateHub("guest-1");

        var exception = await Assert.ThrowsAsync<HubException>(() => hub.SendChatMessage("Hi!"));

        Assert.Equal(expected, exception.Message);
        _clients.DidNotReceiveWithAnyArgs().Clients(default!);
    }

    [Fact]
    public async Task OnDisconnected_ForgetsTheConnectionInTheChat()
    {
        using var hub = CreateHub("guest-1");

        await hub.OnDisconnectedAsync(null);

        _lobbyChat.Received(1).Forget("guest-1");
    }

    [Fact]
    public async Task OnDisconnected_ForgetsTheConnectionOnlyAfterItLeftTheLobby()
    {
        _lobbyManager.CreateLobby("host-1", "Alice", null);
        LobbyRoom? lobbyWhenForgotten = null;
        _lobbyChat
            .When(chat => chat.Forget("host-1"))
            .Do(_ => lobbyWhenForgotten = _lobbyManager.GetLobbyByConnectionId("host-1"));
        using var hub = CreateHub("host-1");

        await hub.OnDisconnectedAsync(null);

        _lobbyChat.Received(1).Forget("host-1");
        Assert.Null(lobbyWhenForgotten);
    }

    [Fact]
    public async Task OnDisconnected_LeavingFails_StillForgetsTheConnection()
    {
        _lobbyManager.CreateLobby("host-1", "Alice", null);
        _groups
            .RemoveFromGroupAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException()));
        using var hub = CreateHub("host-1");

        await Assert.ThrowsAsync<InvalidOperationException>(() => hub.OnDisconnectedAsync(null));

        _lobbyChat.Received(1).Forget("host-1");
    }

    private static ClaimsPrincipal CreateAuthenticatedPrincipal(string userName, Guid? userId = null) =>
        new(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, (userId ?? Guid.NewGuid()).ToString()),
                new Claim(ClaimTypes.Name, userName)
            ],
            "TestAuth"));

    private RaceHub CreateHub(
        string connectionId,
        CancellationToken connectionAborted = default,
        ClaimsPrincipal? user = null)
    {
        var context = Substitute.For<HubCallerContext>();
        context.ConnectionId.Returns(connectionId);
        context.ConnectionAborted.Returns(connectionAborted);
        context.User.Returns(user);

        return new RaceHub(_lobbyManager, _snippetProvider, _playerIdentityResolver, _lobbyChat)
        {
            Context = context,
            Clients = _clients,
            Groups = _groups
        };
    }
}
