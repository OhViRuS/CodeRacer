using CodeRacer.Server.Models;
using CodeRacer.Server.Models.Multiplayer;

namespace CodeRacer.Server.Services;

/// <summary>
/// Normalizes lobby player names, keeps them unique inside one lobby and numbers unnamed guests.
/// Callers must hold <see cref="LobbyRoom.SyncRoot"/> when passing a room's players.
/// </summary>
internal static class LobbyPlayerNames
{
    public static string NormalizeHostName(string hostUserName) =>
        string.IsNullOrWhiteSpace(hostUserName) ? GuestAccount.UserName : hostUserName.Trim();

    public static bool TryResolveForJoin(
        IReadOnlyCollection<LobbyPlayer> existingPlayers,
        string userName,
        Guid? userId,
        out string resolvedUserName)
    {
        var trimmed = userName.Trim();

        // Unnamed guests are numbered instead of refused, so several guests can play together.
        if (userId is null && (trimmed.Length == 0 || GuestAccount.IsReservedUserName(trimmed)))
        {
            resolvedUserName = PickNextGuestName(existingPlayers);
            return true;
        }

        if (IsTaken(existingPlayers, trimmed))
        {
            resolvedUserName = string.Empty;
            return false;
        }

        resolvedUserName = trimmed;
        return true;
    }

    private static string PickNextGuestName(IReadOnlyCollection<LobbyPlayer> existingPlayers)
    {
        if (!IsTaken(existingPlayers, GuestAccount.UserName))
        {
            return GuestAccount.UserName;
        }

        var suffix = 2;
        while (IsTaken(existingPlayers, $"{GuestAccount.UserName} {suffix}"))
        {
            suffix++;
        }

        return $"{GuestAccount.UserName} {suffix}";
    }

    private static bool IsTaken(IReadOnlyCollection<LobbyPlayer> existingPlayers, string candidate) =>
        existingPlayers.Any(existing =>
            string.Equals(existing.UserName.Trim(), candidate, StringComparison.OrdinalIgnoreCase));
}
