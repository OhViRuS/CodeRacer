using CodeRacer.Server.Models.Multiplayer;

namespace CodeRacer.Server.Interfaces;

/// <summary>
/// Read-only access to the active lobbies, for code that only needs to find one, such as the chat.
/// </summary>
public interface ILobbyLookup
{
    /// <summary>Finds a lobby by its code (case-insensitive).</summary>
    LobbyRoom? GetLobby(string lobbyId);

    /// <summary>Finds the lobby the given connection is in.</summary>
    LobbyRoom? GetLobbyByConnectionId(string connectionId);
}
