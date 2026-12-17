using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using CodeRacer.Server.Strategies;

namespace CodeRacer.Server.Tests.Unit;

/// <summary>
/// Each sort strategy has two ways of ranking: Order (for the list) and RankedAhead (for one
/// player's rank). These tests check they always agree, including every tie-break.
/// </summary>
public class LeaderboardSortStrategyTests
{
    private static readonly DateTime Earlier = new(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Later = Earlier.AddMinutes(5);

    public static TheoryData<ILeaderboardSortStrategy> Strategies() =>
    [
        new TypingSpeedLeaderboardSortStrategy(),
        new AccuracyLeaderboardSortStrategy(),
        new CompletionTimeLeaderboardSortStrategy()
    ];

    // Pairs of entries that tie on every criterion before the one that tells them apart,
    // so each tie-break rule of every strategy is exercised.
    private static List<LeaderboardCandidate> Candidates() =>
    [
        Candidate("ana", speed: 90, accuracy: 95, seconds: 20, Earlier),
        Candidate("ben", speed: 90, accuracy: 95, seconds: 20, Earlier),
        Candidate("cid", speed: 90, accuracy: 95, seconds: 20, Later),
        Candidate("dan", speed: 90, accuracy: 99, seconds: 20, Later),
        Candidate("eve", speed: 90, accuracy: 95, seconds: 15, Later),
        Candidate("fay", speed: 120, accuracy: 80, seconds: 25, Later),
        Candidate("gus", speed: 60, accuracy: 100, seconds: 30, Earlier),
        Candidate("hal", speed: 60, accuracy: 100, seconds: 10, Earlier)
    ];

    private static LeaderboardCandidate Candidate(
        string name,
        double speed,
        double accuracy,
        int seconds,
        DateTime createdAt) =>
        new()
        {
            UserId = Guid.NewGuid(),
            UserName = name,
            RaceResultId = Guid.NewGuid(),
            TypingSpeed = speed,
            Accuracy = accuracy,
            CompletionTime = TimeSpan.FromSeconds(seconds),
            CreatedAt = createdAt
        };

    [Theory]
    [MemberData(nameof(Strategies))]
    public void RankedAhead_GivesEveryPlayerTheRankOrderShowsThemAt(ILeaderboardSortStrategy strategy)
    {
        var candidates = Candidates().AsQueryable();
        var ordered = strategy.Order(candidates).ToList();

        for (var position = 0; position < ordered.Count; position++)
        {
            var entry = ordered[position];
            var rank = strategy.RankedAhead(candidates, entry).Count() + 1;

            Assert.True(
                rank == position + 1,
                $"{strategy.SortBy}: {entry.UserName} is #{position + 1} in Order but #{rank} by RankedAhead.");
        }
    }

    [Theory]
    [MemberData(nameof(Strategies))]
    public void RankedAhead_NeverCountsThePlayerThemself(ILeaderboardSortStrategy strategy)
    {
        var entry = Candidates()[0];
        var onlyThisPlayer = new[] { entry }.AsQueryable();

        Assert.Empty(strategy.RankedAhead(onlyThisPlayer, entry));
    }

    [Fact]
    public void Order_PutsTheBestFirstForEachSortOrder()
    {
        var candidates = Candidates().AsQueryable();

        Assert.Equal("fay", new TypingSpeedLeaderboardSortStrategy().Order(candidates).First().UserName);
        Assert.Equal("hal", new AccuracyLeaderboardSortStrategy().Order(candidates).First().UserName);
        Assert.Equal("hal", new CompletionTimeLeaderboardSortStrategy().Order(candidates).First().UserName);
    }
}
