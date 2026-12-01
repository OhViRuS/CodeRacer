using System.Collections.Concurrent;
using System.Security.Cryptography;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using CodeRacer.Server.Models.Multiplayer;

namespace CodeRacer.Server.Services;

/// <summary>
/// Keeps active multiplayer lobbies in memory.
/// <para>
/// Registered as a singleton, so every SignalR connection uses the same instance at the same time:
/// </para>
/// <list type="bullet">
/// <item>The lobby index and the connection-to-lobby index are
/// <see cref="ConcurrentDictionary{TKey, TValue}"/>s, so lookups, inserts and removals from many
/// connections at once cannot corrupt them.</item>
/// <item>Changes inside one lobby are guarded by that lobby's <see cref="LobbyRoom.SyncRoot"/> lock,
/// because they are check-then-act steps (is it full? is the race running? who is the next host?)
/// that must not interleave with another connection's changes.</item>
/// </list>
/// </summary>
public sealed class LobbyManager(TimeProvider timeProvider) : ILobbyManager
{
    public const int LobbyIdLength = 6;

    /// <summary>Matches the upper bound accepted for race results (see SaveRaceResultRequest).</summary>
    public const double MaxWpm = 500.0;

    // Leaves out characters that are easy to confuse: O and 0, I and 1.
    private const string IdCharacters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly ConcurrentDictionary<string, LobbyRoom> _lobbies = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, string> _connectionToLobbyId = new();

    public LobbyRoom CreateLobby(string hostConnectionId, string hostUserName)
    {
        LeaveLobby(hostConnectionId);

        while (true)
        {
            var room = new LobbyRoom
            {
                Id = GenerateId(),
                CreatedAt = _timeProvider.GetUtcNow().UtcDateTime,
                HostConnectionId = hostConnectionId
            };

            lock (room.SyncRoot)
            {
                room.Players[hostConnectionId] = CreatePlayer(room, hostConnectionId, hostUserName, isHost: true);

                // TryAdd instead of a separate "contains" check, so two lobbies can never get the same code.
                if (_lobbies.TryAdd(room.Id, room))
                {
                    _connectionToLobbyId[hostConnectionId] = room.Id;
                    return room;
                }
            }
        }
    }

    public LobbyRoom? GetLobby(string lobbyId) =>
        _lobbies.TryGetValue(lobbyId, out var room) ? room : null;

    public LobbyRoom? GetLobbyByConnectionId(string connectionId) =>
        _connectionToLobbyId.TryGetValue(connectionId, out var lobbyId) ? GetLobby(lobbyId) : null;

    public JoinLobbyResult JoinLobby(string lobbyId, string connectionId, string userName, out LobbyRoom? room) =>
        JoinLobby(lobbyId, connectionId, userName, out room, out _);

    public JoinLobbyResult JoinLobby(
        string lobbyId,
        string connectionId,
        string userName,
        out LobbyRoom? room,
        out LeaveLobbyResult? leftPreviousLobby)
    {
        leftPreviousLobby = null;
        room = GetLobby(lobbyId);
        if (room is null)
        {
            return JoinLobbyResult.NotFound;
        }

        string? previousLobbyId;
        lock (room.SyncRoot)
        {
            if (room.IsClosed)
            {
                room = null;
                return JoinLobbyResult.NotFound;
            }

            if (room.Status == LobbyStatus.Racing)
            {
                room = null;
                return JoinLobbyResult.AlreadyStarted;
            }

            if (room.Players.ContainsKey(connectionId))
            {
                _connectionToLobbyId[connectionId] = room.Id;
                return JoinLobbyResult.Joined;
            }

            if (room.Players.Count >= LobbyRoom.MaxPlayers)
            {
                room = null;
                return JoinLobbyResult.Full;
            }

            room.Players[connectionId] = CreatePlayer(room, connectionId, userName, isHost: false);
            _connectionToLobbyId.TryGetValue(connectionId, out previousLobbyId);
            _connectionToLobbyId[connectionId] = room.Id;
        }

        // Only leave the previous lobby after the new spot and connection mapping are committed,
        // and outside room.SyncRoot so two room locks are never nested.
        if (previousLobbyId is not null
            && !string.Equals(previousLobbyId, room.Id, StringComparison.OrdinalIgnoreCase))
        {
            leftPreviousLobby = RemoveFromLobby(previousLobbyId, connectionId);
        }

        return JoinLobbyResult.Joined;
    }

    public StartRaceResult StartRace(string lobbyId, string hostConnectionId, CodeSnippet snippet, out LobbyRoom? room)
    {
        room = GetLobby(lobbyId);
        if (room is null)
        {
            return StartRaceResult.NotFound;
        }

        lock (room.SyncRoot)
        {
            if (room.IsClosed)
            {
                return StartRaceResult.NotFound;
            }

            if (room.HostConnectionId != hostConnectionId)
            {
                return StartRaceResult.NotHost;
            }

            if (room.Status == LobbyStatus.Racing)
            {
                return StartRaceResult.AlreadyRacing;
            }

            room.Snippet = snippet;
            room.RaceStartedAt = _timeProvider.GetUtcNow().UtcDateTime;
            room.Status = LobbyStatus.Racing;

            foreach (var player in room.Players.Values)
            {
                player.ProgressPercentage = 0;
                player.Wpm = 0;
                player.FinishedAt = null;
            }

            return StartRaceResult.Started;
        }
    }

    public ProgressUpdateResult? UpdateProgress(string connectionId, string? typedText)
    {
        if (typedText is null || typedText.Length > CodeSnippet.MaxCodeTextLength)
        {
            return null;
        }

        var room = GetLobbyByConnectionId(connectionId);
        if (room is null)
        {
            return null;
        }

        lock (room.SyncRoot)
        {
            if (room.IsClosed
                || room.Status != LobbyStatus.Racing
                || room.Snippet is null
                || string.IsNullOrEmpty(room.Snippet.CodeText)
                || !room.Players.TryGetValue(connectionId, out var player)
                || player.IsFinished)
            {
                return null;
            }

            var target = NormalizeLineEndings(room.Snippet.CodeText);
            var input = NormalizeLineEndings(typedText);

            var correctCharacters = CountMatchingPrefix(input, target);
            var isCompleted = string.Equals(input, target, StringComparison.Ordinal);
            var progressPercentage = isCompleted
                ? 100.0
                : Math.Min((double)correctCharacters / target.Length * 100.0, 99.9);

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var elapsed = room.RaceStartedAt.HasValue ? now - room.RaceStartedAt.Value : TimeSpan.Zero;
            var wpm = elapsed.TotalMinutes > 0
                ? Math.Clamp((correctCharacters / 5.0) / elapsed.TotalMinutes, 0, MaxWpm)
                : 0;

            player.ProgressPercentage = progressPercentage;
            player.Wpm = wpm;

            if (isCompleted)
            {
                player.FinishedAt = now;
            }

            var raceFinished = FinishRaceIfEveryoneFinished(room);
            return new ProgressUpdateResult(room, player, progressPercentage, wpm, isCompleted, raceFinished);
        }
    }

    public LeaveLobbyResult? LeaveLobby(string connectionId) =>
        _connectionToLobbyId.TryGetValue(connectionId, out var lobbyId)
            ? RemoveFromLobby(lobbyId, connectionId)
            : null;

    public IReadOnlyList<string>? CloseLobby(string lobbyId, string hostConnectionId)
    {
        var room = GetLobby(lobbyId);
        if (room is null)
        {
            return null;
        }

        lock (room.SyncRoot)
        {
            if (room.IsClosed || room.HostConnectionId != hostConnectionId)
            {
                return null;
            }

            room.IsClosed = true;
            _lobbies.TryRemove(room.Id, out _);

            var connectionIds = room.Players.Keys.ToList();
            room.Players.Clear();

            foreach (var connectionId in connectionIds)
            {
                _connectionToLobbyId.TryRemove(KeyValuePair.Create(connectionId, room.Id));
            }

            return connectionIds;
        }
    }

    private LeaveLobbyResult? RemoveFromLobby(string lobbyId, string connectionId)
    {
        if (!_lobbies.TryGetValue(lobbyId, out var room))
        {
            _connectionToLobbyId.TryRemove(KeyValuePair.Create(connectionId, lobbyId));
            return null;
        }

        lock (room.SyncRoot)
        {
            if (room.IsClosed || !room.Players.Remove(connectionId, out var player))
            {
                return null;
            }

            _connectionToLobbyId.TryRemove(KeyValuePair.Create(connectionId, room.Id));

            if (room.Players.Count == 0)
            {
                room.IsClosed = true;
                _lobbies.TryRemove(room.Id, out _);
                return new LeaveLobbyResult(room, player, RoomClosed: true, RaceFinished: false);
            }

            if (room.HostConnectionId == connectionId)
            {
                var nextHost = room.Players.Values.MinBy(remaining => remaining.JoinOrder)!;
                nextHost.IsHost = true;
                room.HostConnectionId = nextHost.ConnectionId;
            }

            return new LeaveLobbyResult(room, player, RoomClosed: false, FinishRaceIfEveryoneFinished(room));
        }
    }

    // Must be called while room.SyncRoot is held.
    private static bool FinishRaceIfEveryoneFinished(LobbyRoom room)
    {
        if (room.Status != LobbyStatus.Racing || !room.Players.Values.All(player => player.IsFinished))
        {
            return false;
        }

        room.Status = LobbyStatus.Finished;
        return true;
    }

    // Must be called while room.SyncRoot is held (or before the room is shared).
    private static LobbyPlayer CreatePlayer(LobbyRoom room, string connectionId, string userName, bool isHost) =>
        new()
        {
            ConnectionId = connectionId,
            UserName = userName,
            JoinOrder = room.NextJoinOrder++,
            IsHost = isHost
        };

    private static string NormalizeLineEndings(string text) =>
        text.Replace("\r\n", "\n");

    private static int CountMatchingPrefix(string input, string target)
    {
        var maxLength = Math.Min(input.Length, target.Length);
        var count = 0;
        while (count < maxLength && input[count] == target[count])
        {
            count++;
        }

        return count;
    }

    private static string GenerateId()
    {
        Span<char> id = stackalloc char[LobbyIdLength];
        for (var i = 0; i < id.Length; i++)
        {
            id[i] = IdCharacters[RandomNumberGenerator.GetInt32(IdCharacters.Length)];
        }

        return new string(id);
    }
}
