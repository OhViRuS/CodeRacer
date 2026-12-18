using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using CodeRacer.Server.Services;
using CodeRacer.Server.Services.Profile;
using CodeRacer.Server.Tests.TestDoubles;
using NSubstitute;

namespace CodeRacer.Server.Tests.Unit;

/// <summary>
/// Unit tests for UserStatisticsService.
/// The aggregation itself runs in the database (see RepositoryContractTests); these tests check
/// how the service turns the repository's figures into the response.
/// </summary>
public class UserStatisticsServiceTests
{
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IRaceStatisticsQueries _raceStatisticsQueries = Substitute.For<IRaceStatisticsQueries>();
    private readonly ILeaderboardQueries _leaderboardQueries = Substitute.For<ILeaderboardQueries>();
    private readonly IUserStatisticsService _statisticsService;

    private static CancellationToken Cancellation => CancellationToken.None;

    private static DateTime Now => FixedTimeProvider.DefaultNow.UtcDateTime;

    public UserStatisticsServiceTests()
    {
        // The real profile parts, so these tests keep checking the whole profile response.
        var skillLevelClassifier = new SkillLevelClassifier();
        _statisticsService = new UserStatisticsService(
            _userRepository,
            _raceStatisticsQueries,
            skillLevelClassifier,
            new RaceHistorySummarizer(skillLevelClassifier),
            new BestLeaderboardRankFinder(_leaderboardQueries));
    }

    [Fact]
    public async Task GetUserStatisticsAsync_UserWithRaces_MapsRepositoryFigures()
    {
        // Arrange
        var userId = Guid.NewGuid();
        _userRepository.GetByIdAsync(userId, Cancellation).Returns(new User { Id = userId, UserName = "testuser" });
        var figures = new RaceStatistics(3, 123.33, 96.33, 150, 99, TimeSpan.FromSeconds(20), 3, Now.AddDays(-2), Now);
        _raceStatisticsQueries.GetStatisticsByUserIdAsync(userId, Cancellation).Returns(figures);

        // Act
        var result = await _statisticsService.GetUserStatisticsAsync(userId, Cancellation);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(userId, result.UserId);
        Assert.Equal(3, result.TotalRaces);
        Assert.Equal(123.33, result.AverageTypingSpeed);
        Assert.Equal(96.33, result.AverageAccuracy);
        Assert.Equal(150, result.BestTypingSpeed);
        Assert.Equal(TimeSpan.FromSeconds(20), result.BestCompletionTime);
        Assert.Equal(3, result.TotalMistakes);
        Assert.Equal(Now.AddDays(-2), result.FirstRaceDate);
        Assert.Equal(Now, result.LastRaceDate);
    }

    [Fact]
    public async Task GetUserStatisticsAsync_UserWithoutRaces_ReturnsZerosAndNoDates()
    {
        // Arrange
        var userId = Guid.NewGuid();
        _userRepository.GetByIdAsync(userId, Cancellation).Returns(new User { Id = userId, UserName = "testuser" });
        _raceStatisticsQueries.GetStatisticsByUserIdAsync(userId, Cancellation).Returns((RaceStatistics?)null);

        // Act
        var result = await _statisticsService.GetUserStatisticsAsync(userId, Cancellation);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(0, result.TotalRaces);
        Assert.Equal(0.0, result.AverageTypingSpeed);
        Assert.Equal(0.0, result.AverageAccuracy);
        Assert.Equal(0, result.TotalMistakes);
        Assert.Null(result.BestCompletionTime);
        Assert.Null(result.FirstRaceDate);
        Assert.Null(result.LastRaceDate);
    }

    [Fact]
    public async Task GetUserStatisticsAsync_UserNotFound_ReturnsNull()
    {
        // Arrange
        var userId = Guid.NewGuid();
        _userRepository.GetByIdAsync(userId, Cancellation).Returns((User?)null);

        // Act
        var result = await _statisticsService.GetUserStatisticsAsync(userId, Cancellation);

        // Assert
        Assert.Null(result);
        await _raceStatisticsQueries.DidNotReceiveWithAnyArgs().GetStatisticsByUserIdAsync(default, default);
    }

    [Fact]
    public async Task GetUserStatisticsAsync_CancelledToken_ThrowsAndDoesNoWork()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act & Assert
        await Assert.ThrowsAsync<OperationCanceledException>(
            () => _statisticsService.GetUserStatisticsAsync(Guid.NewGuid(), cts.Token));
        Assert.Empty(_userRepository.ReceivedCalls());
        Assert.Empty(_raceStatisticsQueries.ReceivedCalls());
        Assert.Empty(_leaderboardQueries.ReceivedCalls());
    }

    [Fact]
    public async Task GetUserProfileAsync_WithResults_ReturnsSkillTrendAndLanguageBreakdown()
    {
        var userId = Guid.NewGuid();
        var user = new User
        {
            Id = userId,
            UserName = "testuser",
            Email = "test@example.com"
        };
        var figures = new RaceStatistics(5, 65, 96, 80, 99, TimeSpan.FromSeconds(15), 2, Now.AddDays(-4), Now);
        var results = new List<RaceResult>
        {
            new(TimeSpan.FromSeconds(15), 80, 97)
            {
                UserId = userId,
                CodeSnippet = new CodeSnippet { Language = ProgrammingLanguage.Python }
            },
            new(TimeSpan.FromSeconds(20), 50, 95)
            {
                UserId = userId,
                CodeSnippet = new CodeSnippet { Language = ProgrammingLanguage.Python }
            }
        };
        _userRepository.GetByIdAsync(userId, Cancellation).Returns(user);
        _raceStatisticsQueries.GetStatisticsByUserIdAsync(userId, Cancellation).Returns(figures);
        _raceStatisticsQueries.GetProfileResultsByUserIdAsync(userId, Cancellation).Returns(results);
        _leaderboardQueries.GetLeaderboardRankAsync(
            Arg.Any<LeaderboardQuery>(), userId, Cancellation).Returns(4);

        var profile = await _statisticsService.GetUserProfileAsync(userId, Cancellation);

        Assert.NotNull(profile);
        Assert.Equal("Advanced", profile.SkillLevel);
        Assert.Equal(4, profile.LeaderboardRank.Rank);
        Assert.Equal("Python", profile.LeaderboardRank.Language);
        Assert.Equal("Easy", profile.LeaderboardRank.Difficulty);
        Assert.Equal(2, profile.Trend.Count);
        Assert.Single(profile.LanguageStats);
        Assert.Equal("Python", profile.LanguageStats[0].Language);
        Assert.Equal(2, profile.LanguageStats[0].Races);
        Assert.Equal("Getting started", profile.LanguageStats[0].SkillLevel);
        Assert.Equal(2, profile.RecentResults.Count);
    }

    [Fact]
    public async Task GetUserProfileAsync_TrendUsesLatestFifteenResults()
    {
        var userId = Guid.NewGuid();
        _userRepository.GetByIdAsync(userId, Cancellation)
            .Returns(new User { Id = userId, UserName = "testuser", Email = "test@example.com" });
        _raceStatisticsQueries.GetStatisticsByUserIdAsync(userId, Cancellation)
            .Returns(new RaceStatistics(16, 50, 90, 70, 95, TimeSpan.FromSeconds(15), 0, Now.AddDays(-15), Now));

        var results = Enumerable.Range(0, 16)
            .Select(index => new RaceResult(TimeSpan.FromSeconds(15), 50 + index, 90)
            {
                UserId = userId,
                CreatedAt = Now.AddDays(-index),
                CodeSnippet = new CodeSnippet { Language = ProgrammingLanguage.Python }
            })
            .ToList();
        _raceStatisticsQueries.GetProfileResultsByUserIdAsync(userId, Cancellation).Returns(results);
        _leaderboardQueries.GetLeaderboardRankAsync(
            Arg.Any<LeaderboardQuery>(), userId, Cancellation).Returns((int?)null);

        var profile = await _statisticsService.GetUserProfileAsync(userId, Cancellation);

        Assert.NotNull(profile);
        Assert.Equal(15, profile.Trend.Count);
        Assert.Equal(Now.AddDays(-14), profile.Trend[0].Date);
        Assert.Equal(Now, profile.Trend[^1].Date);
    }

    [Fact]
    public async Task GetUserProfileAsync_UserWithoutResults_IsUnrated()
    {
        var userId = Guid.NewGuid();
        _userRepository.GetByIdAsync(userId, Cancellation)
            .Returns(new User { Id = userId, UserName = "testuser", Email = "test@example.com" });
        _raceStatisticsQueries.GetStatisticsByUserIdAsync(userId, Cancellation).Returns((RaceStatistics?)null);
        _raceStatisticsQueries.GetProfileResultsByUserIdAsync(userId, Cancellation).Returns([]);

        var profile = await _statisticsService.GetUserProfileAsync(userId, Cancellation);

        Assert.NotNull(profile);
        Assert.Equal("Unrated", profile.SkillLevel);
        Assert.Empty(profile.Trend);
        Assert.Empty(profile.LanguageStats);
        Assert.Empty(profile.RecentResults);
    }

    [Fact]
    public async Task GetPublicUserProfileAsync_ExistingUser_ReturnsPublicProfileWithoutEmail()
    {
        var userId = Guid.NewGuid();
        var user = new User
        {
            Id = userId,
            UserName = "publicracer",
            Email = "secret@example.com",
            CreatedAt = Now
        };
        _userRepository.GetByIdAsync(userId, Cancellation).Returns(user);
        _raceStatisticsQueries.GetStatisticsByUserIdAsync(userId, Cancellation).Returns((RaceStatistics?)null);
        _raceStatisticsQueries.GetProfileResultsByUserIdAsync(userId, Cancellation).Returns([]);

        var profile = await _statisticsService.GetPublicUserProfileAsync(userId, Cancellation);

        Assert.NotNull(profile);
        Assert.Equal(userId, profile.User.Id);
        Assert.Equal("publicracer", profile.User.UserName);
        Assert.Equal("Unrated", profile.SkillLevel);
    }

    [Fact]
    public async Task GetPublicUserProfileAsync_GuestAccount_ReturnsNullWithoutQueryingRepository()
    {
        var profile = await _statisticsService.GetPublicUserProfileAsync(GuestAccount.Id, Cancellation);

        Assert.Null(profile);
        Assert.Empty(_userRepository.ReceivedCalls());
        Assert.Empty(_raceStatisticsQueries.ReceivedCalls());
    }

    [Fact]
    public async Task GetPublicUserProfileAsync_UnknownUser_ReturnsNull()
    {
        var userId = Guid.NewGuid();
        _userRepository.GetByIdAsync(userId, Cancellation).Returns((User?)null);

        var profile = await _statisticsService.GetPublicUserProfileAsync(userId, Cancellation);

        Assert.Null(profile);
        Assert.Empty(_raceStatisticsQueries.ReceivedCalls());
    }
}
