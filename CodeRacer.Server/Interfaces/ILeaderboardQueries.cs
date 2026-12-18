using CodeRacer.Server.Models;

namespace CodeRacer.Server.Interfaces;

/// <summary>Read access to the global leaderboards.</summary>
public interface ILeaderboardQueries
{
    /// <summary>Gets one selected leaderboard race for each non-guest user.</summary>
    Task<IReadOnlyList<LeaderboardRow>> GetLeaderboardAsync(
        LeaderboardQuery query,
        CancellationToken cancellationToken);

    /// <summary>Gets a user's rank using the exact same context and ordering as the leaderboard.</summary>
    Task<int?> GetLeaderboardRankAsync(
        LeaderboardQuery query,
        Guid userId,
        CancellationToken cancellationToken);
}
