using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models.Multiplayer;

namespace CodeRacer.Server.Tests.TestDoubles;

/// <summary>Shorter calls for tests that do not look at the lobby a player left when joining another.</summary>
public static class LobbyManagerTestExtensions
{
    public static JoinLobbyResult JoinLobby(
        this ILobbyManager lobbyManager,
        string lobbyId,
        string connectionId,
        string userName,
        Guid? userId,
        out LobbyRoom? room) =>
        lobbyManager.JoinLobby(lobbyId, connectionId, userName, userId, out room, out _);
}
