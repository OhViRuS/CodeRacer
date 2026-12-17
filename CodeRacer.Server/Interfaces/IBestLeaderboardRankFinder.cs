using CodeRacer.Server.Dtos;
using CodeRacer.Server.Models;

namespace CodeRacer.Server.Interfaces;

/// <summary>Finds the leaderboard where a player is placed highest.</summary>
public interface IBestLeaderboardRankFinder
{
    /// <summary>
    /// Checks the leaderboards for the languages and difficulties in <paramref name="results"/>.
    /// The returned rank is null when the player is not ranked on any of them.
    /// </summary>
    Task<ProfileLeaderboardRankDto> FindAsync(
        Guid userId,
        IReadOnlyList<RaceResult> results,
        CancellationToken cancellationToken);
}
