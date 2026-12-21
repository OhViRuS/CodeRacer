using CodeRacer.Server.Dtos;
using CodeRacer.Server.Hubs;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using CodeRacer.Server.Models.Multiplayer;
using CodeRacer.Server.Services;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;

namespace CodeRacer.Server.Tests.Integration;

/// <summary>
/// Multiplayer lobbies and races through the real race hub: several SignalR clients connect to the
/// test server, with real login tokens and snippets from the database.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class RaceHubIntegrationTests(CodeRacerWebApplicationFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    private Task<RaceHubTestClient> ConnectAsync(string? token = null) => RaceHubTestClient.ConnectAsync(factory, token);

    // --- Creating a lobby ---

    [Fact]
    public async Task CreateLobby_ReturnsAWaitingLobbyWithTheCallerAsHost()
    {
        await using var host = await ConnectAsync();

        var lobby = await host.CreateLobbyAsync("Alice");

        Assert.Equal(nameof(LobbyStatus.Waiting), lobby.Status);
        Assert.Equal(host.ConnectionId, lobby.HostConnectionId);
        Assert.Equal("Alice", lobby.HostUserName);
        var player = Assert.Single(lobby.Players);
        Assert.True(player.IsHost);
        Assert.Null(player.UserId);
    }

    [Fact]
    public async Task CreateLobby_WithoutAName_PlaysAsGuest()
    {
        await using var host = await ConnectAsync();

        var lobby = await host.CreateLobbyAsync("   ");

        Assert.Equal(GuestAccount.UserName, lobby.HostUserName);
    }

    [Fact]
    public async Task CreateLobby_SignedIn_UsesTheAccountNameAndId()
    {
        var account = await IntegrationTestData.RegisterAsync(_client);
        await using var host = await ConnectAsync(account.Token);

        var lobby = await host.CreateLobbyAsync("SomeoneElse");

        var player = Assert.Single(lobby.Players);
        Assert.Equal(account.User.UserName, player.UserName);
        Assert.Equal(account.User.Id, player.UserId);
    }

    [Fact]
    public async Task CreateLobby_GuestUsingARegisteredName_IsRejected()
    {
        var account = await IntegrationTestData.RegisterAsync(_client);
        await using var guest = await ConnectAsync();

        await RaceHubTestClient.AssertRejectedAsync(
            () => guest.CreateLobbyAsync(account.User.UserName),
            $"User name '{account.User.UserName}' belongs to a registered user. Please sign in to use it.");
    }

    [Fact]
    public async Task CreateLobby_NameLongerThanTheLimit_IsRejected()
    {
        await using var guest = await ConnectAsync();

        await RaceHubTestClient.AssertRejectedAsync(
            () => guest.CreateLobbyAsync(new string('a', PlayerIdentityResolver.MaxUserNameLength + 1)),
            $"User name must be at most {PlayerIdentityResolver.MaxUserNameLength} characters.");
    }

    // --- Joining ---

    [Fact]
    public async Task JoinLobby_TheOtherPlayersSeeTheNewPlayer()
    {
        await using var host = await ConnectAsync();
        await using var guest = await ConnectAsync();
        var created = await host.CreateLobbyAsync("Alice");

        var joined = await guest.JoinLobbyAsync(created.Id, "Bob");

        var update = await host.NextAsync<LobbyRoomDto>(RaceHubEvents.LobbyUpdated);
        Assert.Equal(["Alice", "Bob"], update.Players.Select(player => player.UserName));
        Assert.Equal(created.Id, joined.Id);
        Assert.False(joined.Players.Single(player => player.UserName == "Bob").IsHost);
    }

    [Fact]
    public async Task JoinLobby_CodeInLowerCaseWithSpaces_FindsTheLobby()
    {
        await using var host = await ConnectAsync();
        await using var guest = await ConnectAsync();
        var created = await host.CreateLobbyAsync("Alice");

        var joined = await guest.JoinLobbyAsync($"  {created.Id.ToLowerInvariant()} ", "Bob");

        Assert.Equal(created.Id, joined.Id);
    }

    [Fact]
    public async Task JoinLobby_UnknownCode_IsRejected()
    {
        await using var guest = await ConnectAsync();

        await RaceHubTestClient.AssertRejectedAsync(
            () => guest.JoinLobbyAsync("ZZZZZZ", "Bob"),
            "Lobby 'ZZZZZZ' was not found.");
    }

    // Checks the refusal and that the refused player never hears from the lobby. The moment a race starts
    // during a join is covered by StartGame_DoesNotReachAConnectionThatIsOnlyInTheSignalRGroup.
    [Fact]
    public async Task JoinLobby_FullLobby_IsRejectedAndTheRejectedPlayerGetsNoRaceEvents()
    {
        var players = new List<RaceHubTestClient>();
        try
        {
            for (var i = 0; i < LobbyRoom.MaxPlayers; i++)
            {
                players.Add(await ConnectAsync());
            }

            var lobby = await players[0].CreateLobbyAsync("Host");
            foreach (var player in players.Skip(1))
            {
                await player.JoinLobbyAsync(lobby.Id, "Player");
            }

            await using var latecomer = await ConnectAsync();
            await RaceHubTestClient.AssertRejectedAsync(
                () => latecomer.JoinLobbyAsync(lobby.Id, "Late"),
                $"This lobby is full (maximum {LobbyRoom.MaxPlayers} players).");

            var snippet = await IntegrationTestData.CreateSnippetAsync(_client);
            await players[0].StartGameAsync(lobby.Id, snippet.Id);
            await players[0].NextAsync<GameStartedDto>(RaceHubEvents.GameStarted);

            await latecomer.AssertNoEventAsync(RaceHubEvents.GameStarted);
        }
        finally
        {
            foreach (var player in players)
            {
                await player.DisposeAsync();
            }
        }
    }

    [Fact]
    public async Task JoinLobby_RaceAlreadyRunning_IsRejected()
    {
        await using var host = await ConnectAsync();
        await using var latecomer = await ConnectAsync();
        var lobby = await host.CreateLobbyAsync("Alice");
        await host.StartGameAsync(lobby.Id, (await IntegrationTestData.CreateSnippetAsync(_client)).Id);

        await RaceHubTestClient.AssertRejectedAsync(
            () => latecomer.JoinLobbyAsync(lobby.Id, "Late"),
            "This race has already started.");
    }

    [Fact]
    public async Task JoinLobby_WhileInAnotherLobby_LeavesTheFirstOne()
    {
        await using var firstHost = await ConnectAsync();
        await using var secondHost = await ConnectAsync();
        await using var guest = await ConnectAsync();
        var first = await firstHost.CreateLobbyAsync("Alice");
        var second = await secondHost.CreateLobbyAsync("Cara");
        await guest.JoinLobbyAsync(first.Id, "Bob");
        await firstHost.NextAsync<LobbyRoomDto>(RaceHubEvents.LobbyUpdated);

        await guest.JoinLobbyAsync(second.Id, "Bob");

        var left = await firstHost.NextAsync<PlayerLeftDto>(RaceHubEvents.PlayerLeft);
        Assert.Equal(guest.ConnectionId, left.ConnectionId);
        Assert.Single(left.Lobby.Players);
    }

    // --- Starting a race ---

    [Fact]
    public async Task StartGame_Host_EveryPlayerGetsTheSnippetFromTheDatabase()
    {
        await using var host = await ConnectAsync();
        await using var guest = await ConnectAsync();
        var lobby = await host.CreateLobbyAsync("Alice");
        await guest.JoinLobbyAsync(lobby.Id, "Bob");
        var snippet = await IntegrationTestData.CreateSnippetAsync(_client);

        await host.StartGameAsync(lobby.Id, snippet.Id);

        foreach (var player in new[] { host, guest })
        {
            var started = await player.NextAsync<GameStartedDto>(RaceHubEvents.GameStarted);
            Assert.Equal(snippet.Id, started.Snippet.Id);
            Assert.Equal(snippet.CodeText, started.Snippet.CodeText);
            Assert.Equal(nameof(LobbyStatus.Racing), started.Lobby.Status);
        }
    }

    // JoinLobby adds a connection to the SignalR group before it knows whether the player may join, so
    // a refused player can briefly be in the group. Starting the race must not pull them into it.
    [Fact]
    public async Task StartGame_DoesNotReachAConnectionThatIsOnlyInTheSignalRGroup()
    {
        await using var host = await ConnectAsync();
        await using var outsider = await ConnectAsync();
        var lobby = await host.CreateLobbyAsync("Alice");
        await outsider.CreateLobbyAsync("Eve");
        await factory.Services.GetRequiredService<IHubContext<RaceHub>>()
            .Groups.AddToGroupAsync(outsider.ConnectionId, lobby.Id);

        await host.StartGameAsync(lobby.Id, (await IntegrationTestData.CreateSnippetAsync(_client)).Id);
        await host.NextAsync<GameStartedDto>(RaceHubEvents.GameStarted);

        await outsider.AssertNoEventAsync(RaceHubEvents.GameStarted);
    }

    [Fact]
    public async Task StartGame_NotTheHost_IsRejected()
    {
        await using var host = await ConnectAsync();
        await using var guest = await ConnectAsync();
        var lobby = await host.CreateLobbyAsync("Alice");
        await guest.JoinLobbyAsync(lobby.Id, "Bob");

        await RaceHubTestClient.AssertRejectedAsync(
            () => guest.StartGameAsync(lobby.Id, Guid.NewGuid()),
            "Only the host can start the race.");
        await host.AssertNoEventAsync(RaceHubEvents.GameStarted);
    }

    [Fact]
    public async Task StartGame_UnknownSnippet_IsRejectedAndTheLobbyKeepsWaiting()
    {
        await using var host = await ConnectAsync();
        await using var latecomer = await ConnectAsync();
        var lobby = await host.CreateLobbyAsync("Alice");

        await RaceHubTestClient.AssertRejectedAsync(
            () => host.StartGameAsync(lobby.Id, Guid.NewGuid()),
            "Code snippet not found.");

        var joined = await latecomer.JoinLobbyAsync(lobby.Id, "Bob");
        Assert.Equal(nameof(LobbyStatus.Waiting), joined.Status);
    }

    [Fact]
    public async Task StartGame_UnknownLobby_IsRejected()
    {
        await using var player = await ConnectAsync();

        await RaceHubTestClient.AssertRejectedAsync(
            () => player.StartGameAsync("ZZZZZZ", Guid.NewGuid()),
            "Lobby not found.");
    }

    [Fact]
    public async Task StartGame_RaceAlreadyRunning_IsRejected()
    {
        await using var host = await ConnectAsync();
        var lobby = await host.CreateLobbyAsync("Alice");
        var snippet = await IntegrationTestData.CreateSnippetAsync(_client);
        await host.StartGameAsync(lobby.Id, snippet.Id);

        await RaceHubTestClient.AssertRejectedAsync(
            () => host.StartGameAsync(lobby.Id, snippet.Id),
            "The race is already running.");
    }

    // --- Racing ---

    [Fact]
    public async Task UpdateProgress_PartOfTheSnippet_EveryPlayerSeesTheServerCalculatedProgress()
    {
        await using var host = await ConnectAsync();
        await using var guest = await ConnectAsync();
        var snippet = await StartRaceAsync(host, guest);

        await guest.UpdateProgressAsync(snippet.CodeText[..(snippet.CodeText.Length / 2)]);

        foreach (var player in new[] { host, guest })
        {
            var progress = await player.NextAsync<PlayerProgressDto>(RaceHubEvents.PlayerProgressUpdated);
            Assert.Equal(guest.ConnectionId, progress.ConnectionId);
            Assert.InRange(progress.ProgressPercentage, 1, 99);
            Assert.False(progress.IsFinished);
        }
    }

    [Fact]
    public async Task UpdateProgress_TextWithAMistake_CountsOnlyTheCorrectStart()
    {
        await using var host = await ConnectAsync();
        var snippet = await StartRaceAsync(host);

        await host.UpdateProgressAsync(snippet.CodeText[..4] + "#");

        var progress = await host.NextAsync<PlayerProgressDto>(RaceHubEvents.PlayerProgressUpdated);
        Assert.Equal(4.0 / snippet.CodeText.Length * 100, progress.ProgressPercentage, precision: 6);
    }

    [Fact]
    public async Task UpdateProgress_WholeSnippetBySoloPlayer_FinishesTheRace()
    {
        await using var host = await ConnectAsync();
        var snippet = await StartRaceAsync(host);

        await host.UpdateProgressAsync(snippet.CodeText);

        var progress = await host.NextAsync<PlayerProgressDto>(RaceHubEvents.PlayerProgressUpdated);
        Assert.Equal(100, progress.ProgressPercentage);
        Assert.True(progress.IsFinished);
        var finished = await host.NextAsync<LobbyRoomDto>(RaceHubEvents.GameFinished);
        Assert.Equal(nameof(LobbyStatus.Finished), finished.Status);
        Assert.NotNull(Assert.Single(finished.Players).FinishedAt);
    }

    [Fact]
    public async Task UpdateProgress_RaceEndsOnlyWhenEveryPlayerHasFinished()
    {
        await using var host = await ConnectAsync();
        await using var guest = await ConnectAsync();
        var snippet = await StartRaceAsync(host, guest);

        await host.UpdateProgressAsync(snippet.CodeText);
        await host.NextAsync<PlayerProgressDto>(RaceHubEvents.PlayerProgressUpdated);
        await host.AssertNoEventAsync(RaceHubEvents.GameFinished);

        await guest.UpdateProgressAsync(snippet.CodeText);

        var finished = await host.NextAsync<LobbyRoomDto>(RaceHubEvents.GameFinished);
        Assert.All(finished.Players, player => Assert.True(player.IsFinished));
    }

    [Fact]
    public async Task UpdateProgress_AfterFinishing_IsIgnored()
    {
        await using var host = await ConnectAsync();
        await using var guest = await ConnectAsync();
        var snippet = await StartRaceAsync(host, guest);
        await host.UpdateProgressAsync(snippet.CodeText);
        await host.NextAsync<PlayerProgressDto>(RaceHubEvents.PlayerProgressUpdated);

        await host.UpdateProgressAsync(snippet.CodeText[..2]);

        await host.AssertNoEventAsync(RaceHubEvents.PlayerProgressUpdated);
    }

    [Fact]
    public async Task UpdateProgress_BeforeTheRaceStarts_IsIgnored()
    {
        await using var host = await ConnectAsync();
        await host.CreateLobbyAsync("Alice");

        await host.UpdateProgressAsync("print");

        await host.AssertNoEventAsync(RaceHubEvents.PlayerProgressUpdated);
    }

    // --- Leaving, disconnecting and closing ---

    [Fact]
    public async Task LeaveLobby_TheOthersAreTold()
    {
        await using var host = await ConnectAsync();
        await using var guest = await ConnectAsync();
        var lobby = await host.CreateLobbyAsync("Alice");
        await guest.JoinLobbyAsync(lobby.Id, "Bob");

        await guest.LeaveLobbyAsync();

        var left = await host.NextAsync<PlayerLeftDto>(RaceHubEvents.PlayerLeft);
        Assert.Equal("Bob", left.UserName);
        Assert.Equal(["Alice"], left.Lobby.Players.Select(player => player.UserName));
    }

    [Fact]
    public async Task LeaveLobby_Host_TheNextPlayerBecomesHost()
    {
        await using var host = await ConnectAsync();
        await using var guest = await ConnectAsync();
        var lobby = await host.CreateLobbyAsync("Alice");
        await guest.JoinLobbyAsync(lobby.Id, "Bob");

        await host.LeaveLobbyAsync();

        var left = await guest.NextAsync<PlayerLeftDto>(RaceHubEvents.PlayerLeft);
        Assert.Equal(guest.ConnectionId, left.Lobby.HostConnectionId);
        Assert.True(Assert.Single(left.Lobby.Players).IsHost);
    }

    [Fact]
    public async Task LeaveLobby_LastPlayer_RemovesTheLobby()
    {
        await using var host = await ConnectAsync();
        await using var latecomer = await ConnectAsync();
        var lobby = await host.CreateLobbyAsync("Alice");

        await host.LeaveLobbyAsync();

        await RaceHubTestClient.AssertRejectedAsync(
            () => latecomer.JoinLobbyAsync(lobby.Id, "Bob"),
            $"Lobby '{lobby.Id}' was not found.");
    }

    [Fact]
    public async Task LeaveLobby_LastUnfinishedPlayerLeaves_FinishesTheRaceForTheOthers()
    {
        await using var host = await ConnectAsync();
        await using var guest = await ConnectAsync();
        var snippet = await StartRaceAsync(host, guest);
        await guest.UpdateProgressAsync(snippet.CodeText);

        await host.LeaveLobbyAsync();

        var finished = await guest.NextAsync<LobbyRoomDto>(RaceHubEvents.GameFinished);
        Assert.Equal(nameof(LobbyStatus.Finished), finished.Status);
        Assert.Equal("Bob", Assert.Single(finished.Players).UserName);
    }

    [Fact]
    public async Task Disconnect_ThePlayerIsRemovedAndTheOthersAreTold()
    {
        await using var host = await ConnectAsync();
        var guest = await ConnectAsync();
        var lobby = await host.CreateLobbyAsync("Alice");
        await guest.JoinLobbyAsync(lobby.Id, "Bob");
        var guestConnectionId = guest.ConnectionId;

        await guest.DisposeAsync();

        var left = await host.NextAsync<PlayerLeftDto>(RaceHubEvents.PlayerLeft);
        Assert.Equal(guestConnectionId, left.ConnectionId);
    }

    [Fact]
    public async Task CloseLobby_Host_EveryPlayerIsToldAndTheLobbyIsGone()
    {
        await using var host = await ConnectAsync();
        await using var guest = await ConnectAsync();
        await using var latecomer = await ConnectAsync();
        var lobby = await host.CreateLobbyAsync("Alice");
        await guest.JoinLobbyAsync(lobby.Id, "Bob");

        await host.CloseLobbyAsync(lobby.Id);

        Assert.Equal(lobby.Id, await guest.NextAsync<string>(RaceHubEvents.LobbyClosed));
        Assert.Equal(lobby.Id, await host.NextAsync<string>(RaceHubEvents.LobbyClosed));
        await RaceHubTestClient.AssertRejectedAsync(
            () => latecomer.JoinLobbyAsync(lobby.Id, "Cara"),
            $"Lobby '{lobby.Id}' was not found.");
    }

    [Fact]
    public async Task CloseLobby_NotTheHost_IsRejectedAndTheLobbyStays()
    {
        await using var host = await ConnectAsync();
        await using var guest = await ConnectAsync();
        var lobby = await host.CreateLobbyAsync("Alice");
        await guest.JoinLobbyAsync(lobby.Id, "Bob");

        await RaceHubTestClient.AssertRejectedAsync(
            () => guest.CloseLobbyAsync(lobby.Id),
            "Only the host can close the lobby.");
        await host.AssertNoEventAsync(RaceHubEvents.LobbyClosed);
    }

    // The chat only reads lobbies through ILobbyLookup; it must see the same lobbies the hub changes.
    [Fact]
    public async Task LobbyLookup_IsTheSameLobbyListThatTheHubChanges()
    {
        await using var host = await ConnectAsync();
        var lobby = await host.CreateLobbyAsync("Alice");

        var found = factory.Services.GetRequiredService<ILobbyLookup>().GetLobbyByConnectionId(host.ConnectionId);

        Assert.Equal(lobby.Id, found?.Id);
        Assert.Same(factory.Services.GetRequiredService<ILobbyManager>(), factory.Services.GetRequiredService<ILobbyLookup>());
    }

    private async Task<CodeSnippet> StartRaceAsync(RaceHubTestClient host, RaceHubTestClient? guest = null)
    {
        var lobby = await host.CreateLobbyAsync("Alice");
        if (guest is not null)
        {
            await guest.JoinLobbyAsync(lobby.Id, "Bob");
            await host.NextAsync<LobbyRoomDto>(RaceHubEvents.LobbyUpdated);
        }

        var snippet = await IntegrationTestData.CreateSnippetAsync(_client);
        await host.StartGameAsync(lobby.Id, snippet.Id);
        await host.NextAsync<GameStartedDto>(RaceHubEvents.GameStarted);
        if (guest is not null)
        {
            await guest.NextAsync<GameStartedDto>(RaceHubEvents.GameStarted);
        }

        return snippet;
    }
}
