using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Strategies;

namespace CodeRacer.Server.Tests.TestDoubles;

/// <summary>The same leaderboard sort strategies that Program.cs registers.</summary>
public static class LeaderboardSortStrategies
{
    public static IReadOnlyList<ILeaderboardSortStrategy> All() =>
    [
        new TypingSpeedLeaderboardSortStrategy(),
        new AccuracyLeaderboardSortStrategy(),
        new CompletionTimeLeaderboardSortStrategy()
    ];
}
