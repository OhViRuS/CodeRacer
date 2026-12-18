using CodeRacer.Server.Models;

namespace CodeRacer.Server.Interfaces;

/// <summary>
/// One way to rank the leaderboard. Each sort order keeps all of its ranking rules in one class
/// (best result per player, order, and who ranks ahead of a player), so adding a sort order means
/// adding a strategy instead of editing <see cref="ILeaderboardQueries"/> (Open/Closed Principle).
/// </summary>
public interface ILeaderboardSortStrategy
{
    LeaderboardSortBy SortBy { get; }

    /// <summary>Keeps only each player's best result for this sort order.</summary>
    IQueryable<RaceResult> SelectBest(IQueryable<RaceResult> candidates);

    /// <summary>Orders the leaderboard, best first, with ties broken the same way as <see cref="RankedAhead"/>.</summary>
    IOrderedQueryable<LeaderboardCandidate> Order(IQueryable<LeaderboardCandidate> candidates);

    /// <summary>
    /// The other players' entries that <see cref="Order"/> puts before <paramref name="entry"/>,
    /// so a player's rank is this count plus one without loading the whole leaderboard.
    /// </summary>
    IQueryable<LeaderboardCandidate> RankedAhead(
        IQueryable<LeaderboardCandidate> candidates,
        LeaderboardCandidate entry);
}
