using CodeRacer.Server.Data;
using CodeRacer.Server.Models;
using CodeRacer.Server.Repositories;
using CodeRacer.Server.Tests.TestDoubles;
using Microsoft.EntityFrameworkCore;

namespace CodeRacer.Server.Tests.Unit;

/// <summary>
/// GetLeaderboardRankAsync counts who ranks ahead instead of loading the leaderboard, using the
/// sort strategy's RankedAhead. These tests check it always matches the leaderboard's own order.
/// </summary>
public class LeaderboardRankRepositoryTests
{
    private static readonly DateTime Start = new(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);

    private static async Task<(RaceResultRepository Repository, List<User> Users, CodeSnippet Snippet)> SeedAsync()
    {
        var options = new DbContextOptionsBuilder<CodeRacerDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var context = new CodeRacerDbContext(options);

        var snippet = new CodeSnippet
        {
            Id = Guid.NewGuid(),
            CodeText = "int x = 1;",
            Language = ProgrammingLanguage.CSharp,
            Difficulty = Difficulty.Easy,
            ProgrammingConcept = "Variables"
        };
        var users = Enumerable.Range(0, 5)
            .Select(index => new User
            {
                UserName = $"player{index}",
                Email = $"player{index}@example.com",
                PasswordHash = "hash"
            })
            .ToList();

        context.CodeSnippets.Add(snippet);
        context.Users.AddRange(users);

        // Speeds, accuracies and times that tie in different ways, plus a second, weaker
        // result for player0 so "best result per player" matters too.
        (int User, double Speed, double Accuracy, int Seconds, int Minute)[] results =
        [
            (0, 80, 95, 20, 0),
            (0, 50, 90, 30, 1),
            (1, 80, 95, 20, 2),
            (2, 80, 99, 25, 3),
            (3, 95, 85, 15, 4),
            (4, 60, 100, 12, 5)
        ];

        foreach (var (user, speed, accuracy, seconds, minute) in results)
        {
            context.RaceResults.Add(new RaceResult
            {
                UserId = users[user].Id,
                CodeSnippetId = snippet.Id,
                TypingSpeed = speed,
                Accuracy = accuracy,
                CompletionTime = TimeSpan.FromSeconds(seconds),
                CreatedAt = Start.AddMinutes(minute)
            });
        }

        await context.SaveChangesAsync();
        return (new RaceResultRepository(context, LeaderboardSortStrategies.All()), users, snippet);
    }

    [Theory]
    [InlineData(LeaderboardSortBy.TypingSpeed)]
    [InlineData(LeaderboardSortBy.Accuracy)]
    [InlineData(LeaderboardSortBy.CompletionTime)]
    public async Task GetLeaderboardRankAsync_MatchesThePlayersPositionOnTheLeaderboard(LeaderboardSortBy sortBy)
    {
        var (repository, users, snippet) = await SeedAsync();
        var query = new LeaderboardQuery(sortBy, snippet.Language, snippet.Difficulty, Limit: 100);

        var leaderboard = await repository.GetLeaderboardAsync(query, CancellationToken.None);

        Assert.Equal(users.Count, leaderboard.Count);
        for (var position = 0; position < leaderboard.Count; position++)
        {
            var rank = await repository.GetLeaderboardRankAsync(
                query,
                leaderboard[position].UserId,
                CancellationToken.None);

            Assert.Equal(position + 1, rank);
        }
    }

    [Fact]
    public async Task GetLeaderboardRankAsync_IsNullForAPlayerWithoutResults()
    {
        var (repository, _, snippet) = await SeedAsync();
        var query = new LeaderboardQuery(LeaderboardSortBy.TypingSpeed, snippet.Language, snippet.Difficulty);

        Assert.Null(await repository.GetLeaderboardRankAsync(query, Guid.NewGuid(), CancellationToken.None));
    }

    [Fact]
    public async Task GetLeaderboardAsync_RejectsASortOrderWithoutAStrategy()
    {
        var options = new DbContextOptionsBuilder<CodeRacerDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var repository = new RaceResultRepository(new CodeRacerDbContext(options), []);
        var query = new LeaderboardQuery(LeaderboardSortBy.Accuracy, ProgrammingLanguage.CSharp, Difficulty.Easy);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            repository.GetLeaderboardAsync(query, CancellationToken.None));
    }

    [Fact]
    public void Constructor_RejectsMissingStrategies()
    {
        var options = new DbContextOptionsBuilder<CodeRacerDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        Assert.Throws<ArgumentNullException>(() =>
            new RaceResultRepository(new CodeRacerDbContext(options), null!));
    }
}
