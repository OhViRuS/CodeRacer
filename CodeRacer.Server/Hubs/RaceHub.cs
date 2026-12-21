using CodeRacer.Server.Dtos;
using CodeRacer.Server.Exceptions;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models.Multiplayer;
using Microsoft.AspNetCore.SignalR;

namespace CodeRacer.Server.Hubs;

/// <summary>
/// Real-time endpoint for multiplayer races (mapped to /hubs/race).
/// Lobby state lives in <see cref="ILobbyManager"/>; this hub validates input, calls the manager
/// and tells the players in the lobby's SignalR group what changed.
/// </summary>
public class RaceHub(
    ILobbyManager lobbyManager,
    ICodeSnippetProvider snippetProvider,
    IPlayerIdentityResolver playerIdentityResolver,
    ILobbyChat lobbyChat) : Hub
{
    private readonly ILobbyManager _lobbyManager = lobbyManager;
    private readonly ICodeSnippetProvider _snippetProvider = snippetProvider;
    private readonly IPlayerIdentityResolver _playerIdentityResolver = playerIdentityResolver;
    private readonly ILobbyChat _lobbyChat = lobbyChat;

    /// <summary>Creates a lobby with the caller as host and returns it.</summary>
    public async Task<LobbyRoomDto> CreateLobby(string? userName)
    {
        var player = await ResolvePlayerAsync(userName);

        // Leave any previous lobby first so its remaining players and SignalR group are updated.
        await HandleLeaveAsync();

        var room = _lobbyManager.CreateLobby(Context.ConnectionId, player.UserName, player.UserId);
        await Groups.AddToGroupAsync(Context.ConnectionId, room.Id, CancellationToken.None);

        if (Context.ConnectionAborted.IsCancellationRequested)
        {
            await HandleLeaveAsync();
            throw new OperationCanceledException(Context.ConnectionAborted);
        }

        return room.ToDto();
    }

    /// <summary>Joins a lobby by its code, tells the other players and returns the lobby.</summary>
    public async Task<LobbyRoomDto> JoinLobby(string? lobbyId, string? userName)
    {
        var normalizedLobbyId = NormalizeLobbyId(lobbyId);
        var player = await ResolvePlayerAsync(userName);

        var alreadyInTargetGroup = !string.IsNullOrEmpty(normalizedLobbyId)
            && string.Equals(_lobbyManager.GetLobbyByConnectionId(Context.ConnectionId)?.Id, normalizedLobbyId, StringComparison.OrdinalIgnoreCase);

        // Join the SignalR group before entering the lobby so a concurrent StartGame broadcast is never missed.
        if (!alreadyInTargetGroup && !string.IsNullOrEmpty(normalizedLobbyId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, normalizedLobbyId, CancellationToken.None);
        }

        var result = _lobbyManager.JoinLobby(
            normalizedLobbyId,
            Context.ConnectionId,
            player.UserName,
            player.UserId,
            out var room,
            out var leftPreviousLobby);

        if (result != JoinLobbyResult.Joined || room is null)
        {
            if (!alreadyInTargetGroup && !string.IsNullOrEmpty(normalizedLobbyId))
            {
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, normalizedLobbyId, CancellationToken.None);
            }

            throw new HubException(result switch
            {
                JoinLobbyResult.AlreadyStarted => "This race has already started.",
                JoinLobbyResult.Full => $"This lobby is full (maximum {LobbyRoom.MaxPlayers} players).",
                _ => $"Lobby '{normalizedLobbyId}' was not found."
            });
        }

        if (leftPreviousLobby is not null)
        {
            await NotifyLeaveAsync(leftPreviousLobby);
        }

        if (Context.ConnectionAborted.IsCancellationRequested)
        {
            await HandleLeaveAsync();
            throw new OperationCanceledException(Context.ConnectionAborted);
        }

        if (!room.TryToDto(out var lobby))
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, room.Id, CancellationToken.None);
            throw new HubException($"Lobby '{normalizedLobbyId}' was not found.");
        }

        await Clients.OthersInGroup(room.Id).SendAsync(RaceHubEvents.LobbyUpdated, lobby, CancellationToken.None);

        return lobby;
    }

    /// <summary>Starts a race for everyone in the lobby with the selected snippet. Host only.</summary>
    public async Task StartGame(string? lobbyId, Guid snippetId)
    {
        var normalizedLobbyId = NormalizeLobbyId(lobbyId);

        // Checked before the database call so non-hosts cannot trigger queries; checked again under the lock below.
        var existing = _lobbyManager.GetLobby(normalizedLobbyId)
            ?? throw new HubException("Lobby not found.");

        if (existing.ToDto().HostConnectionId != Context.ConnectionId)
        {
            throw new HubException("Only the host can start the race.");
        }

        var snippet = await _snippetProvider.GetByIdAsync(
            snippetId,
            Context.ConnectionAborted)
            ?? throw new HubException("Code snippet not found.");

        var result = _lobbyManager.StartRace(
            normalizedLobbyId,
            Context.ConnectionId,
            snippet,
            out var room);

        if (result != StartRaceResult.Started || room is null)
        {
            throw new HubException(result switch
            {
                StartRaceResult.NotHost => "Only the host can start the race.",
                StartRaceResult.AlreadyRacing => "The race is already running.",
                _ => "Lobby not found."
            });
        }

        // Once lobby state has changed, notify all players even if the caller's own connection drops.
        // Sent to the players themselves, not the SignalR group: JoinLobby adds a connection to the group
        // before knowing that it may join. Nobody can join a running race, so this list is complete.
        if (room.TryToDto(out var startedLobby))
        {
            await Clients.Clients(startedLobby.Players.Select(player => player.ConnectionId).ToList()).SendAsync(
                RaceHubEvents.GameStarted,
                new GameStartedDto(snippet, startedLobby),
                CancellationToken.None);
        }
    }

    /// <summary>
    /// Validates the caller's typed text against the active snippet, broadcasts server-calculated progress,
    /// and ends the race once every player has completed the snippet.
    /// </summary>
    public async Task UpdateProgress(string? typedText)
    {
        var result = _lobbyManager.UpdateProgress(Context.ConnectionId, typedText);
        if (result is null)
        {
            return;
        }

        var progress = new PlayerProgressDto(
            Context.ConnectionId,
            result.ProgressPercentage,
            result.Wpm,
            result.IsFinished);

        await Clients.Group(result.Room.Id).SendAsync(RaceHubEvents.PlayerProgressUpdated, progress, CancellationToken.None);

        if (result.RaceFinished && result.Room.TryToDto(out var finishedLobby))
        {
            await Clients.Group(result.Room.Id).SendAsync(RaceHubEvents.GameFinished, finishedLobby, CancellationToken.None);
        }
    }

    /// <summary>Sends a chat message to everyone in the caller's lobby, the caller included.</summary>
    public async Task SendChatMessage(string? text)
    {
        var result = _lobbyChat.CreateMessage(Context.ConnectionId, text);

        if (result.Status != SendChatMessageStatus.Sent || result.Message is null || result.RecipientConnectionIds is null)
        {
            throw new HubException(result.Status switch
            {
                SendChatMessageStatus.Empty => "The message cannot be empty.",
                SendChatMessageStatus.TooLong => $"The message must be at most {ILobbyChat.MaxMessageLength} characters.",
                SendChatMessageStatus.TooManyMessages => "You are sending messages too fast. Wait a few seconds.",
                _ => "You are not in a lobby."
            });
        }

        // Not to the SignalR group: JoinLobby adds a connection to it before knowing that the player may join.
        await Clients.Clients(result.RecipientConnectionIds).SendAsync(
            RaceHubEvents.ChatMessageReceived,
            result.Message,
            CancellationToken.None);
    }

    /// <summary>Leaves the caller's current lobby.</summary>
    public Task LeaveLobby() => HandleLeaveAsync();

    /// <summary>Closes the lobby for everyone. Host only.</summary>
    public async Task CloseLobby(string? lobbyId)
    {
        var normalizedLobbyId = NormalizeLobbyId(lobbyId);
        var connectionIds = _lobbyManager.CloseLobby(normalizedLobbyId, Context.ConnectionId)
            ?? throw new HubException("Only the host can close the lobby.");

        await Clients.Group(normalizedLobbyId).SendAsync(RaceHubEvents.LobbyClosed, normalizedLobbyId, CancellationToken.None);

        foreach (var connectionId in connectionIds)
        {
            await Groups.RemoveFromGroupAsync(connectionId, normalizedLobbyId, CancellationToken.None);
        }
    }

    /// <summary>Removes a player whose browser tab closed or whose connection dropped.</summary>
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        try
        {
            await HandleLeaveAsync();
        }
        finally
        {
            // After leaving: a message still being handled could otherwise bring the connection back.
            _lobbyChat.Forget(Context.ConnectionId);
        }

        await base.OnDisconnectedAsync(exception);
    }

    private async Task HandleLeaveAsync()
    {
        var result = _lobbyManager.LeaveLobby(Context.ConnectionId);
        if (result is not null)
        {
            await NotifyLeaveAsync(result);
        }
    }

    private async Task NotifyLeaveAsync(LeaveLobbyResult result)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, result.Room.Id, CancellationToken.None);

        if (result.RoomClosed || !result.Room.TryToDto(out var lobby))
        {
            return;
        }

        await Clients.Group(result.Room.Id).SendAsync(
            RaceHubEvents.PlayerLeft,
            new PlayerLeftDto(Context.ConnectionId, result.Player.UserName, lobby),
            CancellationToken.None);

        if (result.RaceFinished)
        {
            await Clients.Group(result.Room.Id).SendAsync(RaceHubEvents.GameFinished, lobby, CancellationToken.None);
        }
    }

    private static string NormalizeLobbyId(string? lobbyId) =>
        lobbyId?.Trim().ToUpperInvariant() ?? string.Empty;

    // Shared by CreateLobby and JoinLobby: a rejected guest name is shown to the player as it is.
    private async Task<PlayerIdentity> ResolvePlayerAsync(string? requestedName)
    {
        try
        {
            return await _playerIdentityResolver.ResolveAsync(Context.User, requestedName, Context.ConnectionAborted);
        }
        catch (PlayerNameRejectedException exception)
        {
            throw new HubException(exception.Message);
        }
    }
}
