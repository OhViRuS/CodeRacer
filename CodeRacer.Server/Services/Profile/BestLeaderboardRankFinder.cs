using CodeRacer.Server.Dtos;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;

namespace CodeRacer.Server.Services.Profile;

/// <summary>
/// Looks up the player's rank on each leaderboard they have raced on (every language and
/// difficulty in their history, sorted by each of <see cref="SortOrders"/>) and returns the best
/// one. Stops early at rank 1, since nothing can beat it.
/// </summary>
public sealed class BestLeaderboardRankFinder(ILeaderboardQueries leaderboardQueries) : IBestLeaderboardRankFinder
{
    /// <summary>The sort orders the leaderboard page offers.</summary>
    public static readonly IReadOnlyList<LeaderboardSortBy> SortOrders =
        [LeaderboardSortBy.TypingSpeed, LeaderboardSortBy.Accuracy];

    private readonly ILeaderboardQueries _leaderboardQueries = leaderboardQueries;

    public async Task<ProfileLeaderboardRankDto> FindAsync(
        Guid userId,
        IReadOnlyList<RaceResult> results,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(results);

        var combinations = results
            .Where(result => result.CodeSnippet != null)
            .Select(result => (result.CodeSnippet!.Language, result.CodeSnippet.Difficulty))
            .Distinct()
            .ToList();

        if (combinations.Count == 0)
        {
            return Unranked(ProgrammingLanguage.Python, Difficulty.Easy);
        }

        ProfileLeaderboardRankDto? bestPlacement = null;

        foreach (var (language, difficulty) in combinations)
        {
            foreach (var sortBy in SortOrders)
            {
                var rank = await _leaderboardQueries.GetLeaderboardRankAsync(
                    new LeaderboardQuery(sortBy, language, difficulty),
                    userId,
                    cancellationToken);

                if (rank.HasValue && (bestPlacement?.Rank == null || rank.Value < bestPlacement.Rank.Value))
                {
                    bestPlacement = new ProfileLeaderboardRankDto(
                        rank,
                        sortBy.ToString(),
                        language.ToString(),
                        difficulty.ToString(),
                        null);

                    if (rank.Value == 1)
                    {
                        return bestPlacement;
                    }
                }
            }
        }

        // Not ranked anywhere: point at the first leaderboard the player raced on.
        return bestPlacement ?? Unranked(combinations[0].Language, combinations[0].Difficulty);
    }

    private static ProfileLeaderboardRankDto Unranked(ProgrammingLanguage language, Difficulty difficulty) =>
        new(
            null,
            LeaderboardSortBy.TypingSpeed.ToString(),
            language.ToString(),
            difficulty.ToString(),
            null);
}
