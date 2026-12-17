using CodeRacer.Server.Dtos;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using CodeRacer.Server.Services;
using NSubstitute;

namespace CodeRacer.Server.Tests.Unit.Profile;

/// <summary>
/// Checks that UserStatisticsService only puts the profile together and leaves the rules to its
/// injected parts. UserStatisticsServiceTests covers the same service with the real parts.
/// </summary>
public class UserStatisticsServiceDependencyTests
{
    private static readonly Guid UserId = Guid.NewGuid();

    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly IRaceStatisticsQueries _results = Substitute.For<IRaceStatisticsQueries>();
    private readonly ISkillLevelClassifier _classifier = Substitute.For<ISkillLevelClassifier>();
    private readonly IRaceHistorySummarizer _summarizer = Substitute.For<IRaceHistorySummarizer>();
    private readonly IBestLeaderboardRankFinder _rankFinder = Substitute.For<IBestLeaderboardRankFinder>();
    private readonly UserStatisticsService _service;

    public UserStatisticsServiceDependencyTests()
    {
        _service = new UserStatisticsService(_users, _results, _classifier, _summarizer, _rankFinder);
    }

    [Fact]
    public async Task GetUserProfileAsync_UsesEachPartsResult()
    {
        var history = new List<RaceResult> { new() { UserId = UserId } };
        var summary = new RaceHistorySummary(
            [new ProfileTrendPointDto(DateTime.UtcNow, 50, 95)],
            [new ProfileLanguageStatsDto("Python", 1, 50, 95, "Getting started")],
            []);
        var rank = new ProfileLeaderboardRankDto(2, "Accuracy", "Python", "Easy", null);

        _users.GetByIdAsync(UserId, Arg.Any<CancellationToken>())
            .Returns(new User { Id = UserId, UserName = "ana", Email = "ana@example.com" });
        _results.GetStatisticsByUserIdAsync(UserId, Arg.Any<CancellationToken>())
            .Returns(new RaceStatistics(1, 50, 95, 50, 95, TimeSpan.FromSeconds(9), 0, DateTime.UtcNow, DateTime.UtcNow));
        _results.GetProfileResultsByUserIdAsync(UserId, Arg.Any<CancellationToken>()).Returns(history);
        _summarizer.Summarize(history).Returns(summary);
        _rankFinder.FindAsync(UserId, history, Arg.Any<CancellationToken>()).Returns(rank);
        _classifier.Classify(1, 50, 95).Returns("Custom level");

        var profile = await _service.GetUserProfileAsync(UserId, CancellationToken.None);

        Assert.NotNull(profile);
        Assert.Equal("Custom level", profile.SkillLevel);
        Assert.Same(summary.Trend, profile.Trend);
        Assert.Same(summary.LanguageStats, profile.LanguageStats);
        Assert.Same(summary.RecentResults, profile.RecentResults);
        Assert.Same(rank, profile.LeaderboardRank);
    }

    [Fact]
    public async Task GetUserProfileAsync_UnknownUserAsksNoPart()
    {
        _users.GetByIdAsync(UserId, Arg.Any<CancellationToken>()).Returns((User?)null);

        Assert.Null(await _service.GetUserProfileAsync(UserId, CancellationToken.None));

        _summarizer.DidNotReceive().Summarize(Arg.Any<IReadOnlyList<RaceResult>>());
        await _rankFinder.DidNotReceive().FindAsync(
            Arg.Any<Guid>(),
            Arg.Any<IReadOnlyList<RaceResult>>(),
            Arg.Any<CancellationToken>());
    }
}
