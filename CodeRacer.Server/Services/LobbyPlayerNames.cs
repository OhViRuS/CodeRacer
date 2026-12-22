using System.Globalization;
using System.Text;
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
        NormalizeForComparison(hostUserName).Length == 0 ? GuestAccount.UserName : hostUserName.Trim();

    public static bool TryResolveForJoin(
        IReadOnlyCollection<LobbyPlayer> existingPlayers,
        string userName,
        Guid? userId,
        out string resolvedUserName)
    {
        var comparisonKey = NormalizeForComparison(userName);

        // Unnamed guests are numbered instead of refused, so several guests can play together.
        if (userId is null && (comparisonKey.Length == 0 || GuestAccount.IsReservedUserName(comparisonKey)))
        {
            resolvedUserName = PickNextGuestName(existingPlayers);
            return true;
        }

        if (IsTaken(existingPlayers, comparisonKey))
        {
            resolvedUserName = string.Empty;
            return false;
        }

        resolvedUserName = userName.Trim();
        return true;
    }

    /// <summary>
    /// Applies NFKC, strips zero-width/formatting characters and collapses inner whitespace so
    /// visually identical names compare equal.
    /// </summary>
    internal static string NormalizeForComparison(string name)
    {
        var normalized = name.Normalize(NormalizationForm.FormKC);
        var builder = new StringBuilder(normalized.Length);
        var previousWasSpace = false;

        foreach (var rune in normalized.EnumerateRunes())
        {
            if (Rune.GetUnicodeCategory(rune) == UnicodeCategory.Format)
            {
                continue;
            }

            if (Rune.IsWhiteSpace(rune))
            {
                if (builder.Length > 0)
                {
                    previousWasSpace = true;
                }

                continue;
            }

            if (previousWasSpace)
            {
                builder.Append(' ');
                previousWasSpace = false;
            }

            builder.Append(rune);
        }

        return builder.ToString();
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

    private static bool IsTaken(IReadOnlyCollection<LobbyPlayer> existingPlayers, string comparisonKey) =>
        existingPlayers.Any(existing =>
            string.Equals(NormalizeForComparison(existing.UserName), comparisonKey, StringComparison.OrdinalIgnoreCase));
}
