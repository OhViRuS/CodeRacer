using CodeRacer.Server.Models;
using CodeRacer.Server.Models.Multiplayer;

namespace CodeRacer.Server.Interfaces;

/// <summary>
/// Active multiplayer lobbies kept in memory and shared by all SignalR connections. Finding a lobby is
/// in <see cref="ILobbyLookup"/>, so code that only reads lobbies does not depend on the changes here.
/// </summary>
public interface ILobbyManager : ILobbyLookup
{
    /// <summary>Creates a lobby with the caller as host, leaving any lobby the caller was in.</summary>
    /// <exception cref="InvalidOperationException">No usable lobby code could be generated.</exception>
    LobbyRoom CreateLobby(string hostConnectionId, string hostUserName, Guid? hostUserId);

    /// <summary>
    /// Adds a player to a lobby that is not currently racing and not full.
    /// The caller leaves their previous lobby only when joining the new one succeeds, returning
    /// the departure details in <paramref name="leftPreviousLobby"/>.
    /// </summary>
    JoinLobbyResult JoinLobby(
        string lobbyId,
        string connectionId,
        string userName,
        Guid? userId,
        out LobbyRoom? room,
        out LeaveLobbyResult? leftPreviousLobby);

    /// <summary>Starts a race with <paramref name="snippet"/> for every player. Only the host can start it.</summary>
    StartRaceResult StartRace(string lobbyId, string hostConnectionId, CodeSnippet snippet, out LobbyRoom? room);

    /// <summary>
    /// Validates a player's typed text against the active race snippet, calculates progress and WPM
    /// server-side, and marks the player finished only when the full snippet matches. Returns null
    /// when the update is ignored (not in a lobby, no race running, player already finished, or invalid input).
    /// </summary>
    ProgressUpdateResult? UpdateProgress(string connectionId, string? typedText);

    /// <summary>
    /// Removes a connection from its lobby, handing the host role to the earliest remaining player
    /// and removing the lobby when it becomes empty. Returns null when the connection was in no lobby.
    /// </summary>
    LeaveLobbyResult? LeaveLobby(string connectionId);

    /// <summary>
    /// Removes a lobby. Only the host can close it. Returns the connection IDs that were in the lobby,
    /// or null when the lobby does not exist or the caller is not the host.
    /// </summary>
    IReadOnlyList<string>? CloseLobby(string lobbyId, string hostConnectionId);
}
