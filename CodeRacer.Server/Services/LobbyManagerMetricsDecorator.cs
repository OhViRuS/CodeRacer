using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using CodeRacer.Server.Models.Multiplayer;

namespace CodeRacer.Server.Services;

/// <summary>
/// Decorator that records lobby and race metrics around another <see cref="ILobbyManager"/>.
/// Every call is passed to the wrapped manager unchanged; the metrics are read from what it returns
/// (a lobby created, a race started, <c>RoomClosed</c>, <c>RaceFinished</c>). This keeps
/// <see cref="LobbyManager"/> closed for modification: adding metrics did not change it.
/// </summary>
public sealed class LobbyManagerMetricsDecorator(ILobbyManager inner, ICodeRacerMetrics metrics) : ILobbyManager
{
    private readonly ILobbyManager _inner = inner;
    private readonly ICodeRacerMetrics _metrics = metrics;

    public LobbyRoom CreateLobby(string hostConnectionId, string hostUserName, Guid? hostUserId = null)
    {
        // Creating a lobby first leaves the caller's previous one, which closes it if they were alone.
        // The wrapped manager does that internally and discards the result, so leave here first to see it;
        // its own leave then finds nothing to do.
        RecordLeave(_inner.LeaveLobby(hostConnectionId));

        var room = _inner.CreateLobby(hostConnectionId, hostUserName, hostUserId);
        _metrics.LobbyOpened();
        return room;
    }

    public LobbyRoom? GetLobby(string lobbyId) => _inner.GetLobby(lobbyId);

    public LobbyRoom? GetLobbyByConnectionId(string connectionId) => _inner.GetLobbyByConnectionId(connectionId);

    public JoinLobbyResult JoinLobby(
        string lobbyId,
        string connectionId,
        string userName,
        out LobbyRoom? room,
        Guid? userId = null) =>
        JoinLobby(lobbyId, connectionId, userName, out room, out _, userId);

    public JoinLobbyResult JoinLobby(
        string lobbyId,
        string connectionId,
        string userName,
        out LobbyRoom? room,
        out LeaveLobbyResult? leftPreviousLobby,
        Guid? userId = null)
    {
        var result = _inner.JoinLobby(lobbyId, connectionId, userName, out room, out leftPreviousLobby, userId);
        RecordLeave(leftPreviousLobby);
        return result;
    }

    public StartRaceResult StartRace(string lobbyId, string hostConnectionId, CodeSnippet snippet, out LobbyRoom? room)
    {
        var result = _inner.StartRace(lobbyId, hostConnectionId, snippet, out room);
        if (result == StartRaceResult.Started)
        {
            _metrics.RaceStarted(snippet.Language);
        }

        return result;
    }

    public ProgressUpdateResult? UpdateProgress(string connectionId, string? typedText)
    {
        var result = _inner.UpdateProgress(connectionId, typedText);
        if (result?.RaceFinished == true)
        {
            _metrics.RaceFinished();
        }

        return result;
    }

    public LeaveLobbyResult? LeaveLobby(string connectionId)
    {
        var result = _inner.LeaveLobby(connectionId);
        RecordLeave(result);
        return result;
    }

    public IReadOnlyList<string>? CloseLobby(string lobbyId, string hostConnectionId)
    {
        var connectionIds = _inner.CloseLobby(lobbyId, hostConnectionId);
        if (connectionIds is not null)
        {
            _metrics.LobbyClosed();
        }

        return connectionIds;
    }

    private void RecordLeave(LeaveLobbyResult? result)
    {
        if (result is null)
        {
            return;
        }

        if (result.RoomClosed)
        {
            _metrics.LobbyClosed();
        }

        if (result.RaceFinished)
        {
            _metrics.RaceFinished();
        }
    }
}
