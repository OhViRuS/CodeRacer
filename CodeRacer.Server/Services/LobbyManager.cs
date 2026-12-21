using System.Collections.Concurrent;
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
/// <para>
/// It only holds lobby state. Scoring typed text is done by an <see cref="IRaceProgressCalculator"/>
/// and lobby codes come from an <see cref="ILobbyIdGenerator"/>, both injected (Single Responsibility
/// and Dependency Inversion).
/// </para>
/// </summary>
public sealed class LobbyManager(
    TimeProvider timeProvider,
    IRaceProgressCalculator progressCalculator,
    ILobbyIdGenerator lobbyIdGenerator) : ILobbyManager
{
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly IRaceProgressCalculator _progressCalculator = progressCalculator;
    private readonly ILobbyIdGenerator _lobbyIdGenerator = lobbyIdGenerator;
    private readonly ConcurrentDictionary<string, LobbyRoom> _lobbies = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, string> _connectionToLobbyId = new();

    /// <summary>
    /// How many codes CreateLobby tries before giving up. A collision is very unlikely (32^6 codes),
    /// so running out of attempts means the ID generator is faulty, not that the lobbies are full.
    /// </summary>
    public const int MaxLobbyIdAttempts = 10;

    public LobbyRoom CreateLobby(string hostConnectionId, string hostUserName, Guid? hostUserId)
    {
        LeaveLobby(hostConnectionId);

        for (var attempt = 0; attempt < MaxLobbyIdAttempts; attempt++)
        {
            var lobbyId = _lobbyIdGenerator.Generate();
            if (string.IsNullOrWhiteSpace(lobbyId))
            {
                throw new InvalidOperationException("The lobby ID generator returned an empty ID.");
            }

            var room = new LobbyRoom
            {
                Id = lobbyId,
                CreatedAt = _timeProvider.GetUtcNow().UtcDateTime,
                HostConnectionId = hostConnectionId
            };

            lock (room.SyncRoot)
            {
                var normalizedHostName = string.IsNullOrWhiteSpace(hostUserName)
                    ? GuestAccount.UserName
                    : hostUserName.Trim();
                room.Players[hostConnectionId] = CreatePlayer(room, hostConnectionId, normalizedHostName, hostUserId, isHost: true);

                // TryAdd instead of a separate "contains" check, so two lobbies can never get the same code.
                if (_lobbies.TryAdd(room.Id, room))
                {
                    _connectionToLobbyId[hostConnectionId] = room.Id;
                    return room;
                }
            }
        }

        throw new InvalidOperationException(
            $"Could not find a free lobby ID after {MaxLobbyIdAttempts} attempts.");
    }

    public LobbyRoom? GetLobby(string lobbyId) =>
        _lobbies.TryGetValue(lobbyId, out var room) ? room : null;

    public LobbyRoom? GetLobbyByConnectionId(string connectionId) =>
        _connectionToLobbyId.TryGetValue(connectionId, out var lobbyId) ? GetLobby(lobbyId) : null;

    public JoinLobbyResult JoinLobby(
        string lobbyId,
        string connectionId,
        string userName,
        Guid? userId,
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

            if (!TryResolveJoinUserName(room, userName, userId, out var resolvedUserName))
            {
                room = null;
                return JoinLobbyResult.NameTaken;
            }

            room.Players[connectionId] = CreatePlayer(room, connectionId, resolvedUserName, userId, isHost: false);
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

            var now = _timeProvider.GetUtcNow().UtcDateTime;
            var elapsed = room.RaceStartedAt.HasValue ? now - room.RaceStartedAt.Value : TimeSpan.Zero;
            var progress = _progressCalculator.Calculate(room.Snippet.CodeText, typedText, elapsed);

            player.ProgressPercentage = progress.ProgressPercentage;
            player.Wpm = progress.Wpm;

            if (progress.IsCompleted)
            {
                player.FinishedAt = now;
            }

            var raceFinished = FinishRaceIfEveryoneFinished(room);
            return new ProgressUpdateResult(
                room,
                player,
                progress.ProgressPercentage,
                progress.Wpm,
                progress.IsCompleted,
                raceFinished);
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
    private static bool TryResolveJoinUserName(
        LobbyRoom room,
        string userName,
        Guid? userId,
        out string resolvedUserName)
    {
        var trimmed = userName.Trim();

        // Unnamed guests are numbered instead of refused, so several guests can play together.
        if (userId is null && (trimmed.Length == 0 || GuestAccount.IsReservedUserName(trimmed)))
        {
            resolvedUserName = PickNextGuestName(room);
            return true;
        }

        if (IsNameTaken(room, trimmed))
        {
            resolvedUserName = string.Empty;
            return false;
        }

        resolvedUserName = trimmed;
        return true;
    }

    // Must be called while room.SyncRoot is held.
    private static string PickNextGuestName(LobbyRoom room)
    {
        if (!IsNameTaken(room, GuestAccount.UserName))
        {
            return GuestAccount.UserName;
        }

        var suffix = 2;
        while (IsNameTaken(room, $"{GuestAccount.UserName} {suffix}"))
        {
            suffix++;
        }

        return $"{GuestAccount.UserName} {suffix}";
    }

    // Must be called while room.SyncRoot is held.
    private static bool IsNameTaken(LobbyRoom room, string candidate) =>
        room.Players.Values.Any(existing =>
            string.Equals(existing.UserName.Trim(), candidate, StringComparison.OrdinalIgnoreCase));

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
    private static LobbyPlayer CreatePlayer(
        LobbyRoom room,
        string connectionId,
        string userName,
        Guid? userId,
        bool isHost) =>
        new()
        {
            ConnectionId = connectionId,
            UserName = userName,
            UserId = userId,
            JoinOrder = room.NextJoinOrder++,
            IsHost = isHost
        };
}
