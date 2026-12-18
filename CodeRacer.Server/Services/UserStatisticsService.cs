using CodeRacer.Server.Dtos;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;

namespace CodeRacer.Server.Services;

/// <summary>
/// Builds a user's statistics and profile. The figures are aggregated by the database, so the cost
/// does not grow with the number of races (the shared guest account can have very many).
/// <para>
/// It only loads the data and puts the profile together. The skill level rules, the history
/// sections and the best leaderboard placement each live in their own injected class
/// (Single Responsibility, Dependency Inversion).
/// </para>
/// </summary>
public class UserStatisticsService(
    IUserRepository userRepository,
    IRaceStatisticsQueries raceStatisticsQueries,
    ISkillLevelClassifier skillLevelClassifier,
    IRaceHistorySummarizer raceHistorySummarizer,
    IBestLeaderboardRankFinder bestLeaderboardRankFinder) : IUserStatisticsService
{
    private readonly IUserRepository _userRepository = userRepository;
    private readonly IRaceStatisticsQueries _raceStatisticsQueries = raceStatisticsQueries;
    private readonly ISkillLevelClassifier _skillLevelClassifier = skillLevelClassifier;
    private readonly IRaceHistorySummarizer _raceHistorySummarizer = raceHistorySummarizer;
    private readonly IBestLeaderboardRankFinder _bestLeaderboardRankFinder = bestLeaderboardRankFinder;

    public async Task<UserStatisticsDto?> GetUserStatisticsAsync(Guid userId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user == null)
        {
            return null;
        }

        return await LoadUserStatisticsAsync(userId, cancellationToken);
    }

    public async Task<UserProfileDto?> GetUserProfileAsync(Guid userId, CancellationToken cancellationToken)
    {
        var loaded = await LoadProfileDataAsync(userId, excludeGuest: false, cancellationToken);
        if (loaded == null)
        {
            return null;
        }

        var (user, statistics, skillLevel, history, leaderboardRank) = loaded.Value;
        return new UserProfileDto(
            new UserDto(user.Id, user.UserName, user.Email, user.CreatedAt),
            statistics,
            skillLevel,
            history.Trend,
            history.LanguageStats,
            history.RecentResults,
            leaderboardRank);
    }

    public async Task<PublicUserProfileDto?> GetPublicUserProfileAsync(Guid userId, CancellationToken cancellationToken)
    {
        var loaded = await LoadProfileDataAsync(userId, excludeGuest: true, cancellationToken);
        if (loaded == null)
        {
            return null;
        }

        var (user, statistics, skillLevel, history, leaderboardRank) = loaded.Value;
        return new PublicUserProfileDto(
            new PublicUserDto(user.Id, user.UserName, user.CreatedAt),
            statistics,
            skillLevel,
            history.Trend,
            history.LanguageStats,
            history.RecentResults,
            leaderboardRank);
    }

    private async Task<(
        User User,
        UserStatisticsDto Statistics,
        string SkillLevel,
        RaceHistorySummary History,
        ProfileLeaderboardRankDto LeaderboardRank)?> LoadProfileDataAsync(
        Guid userId,
        bool excludeGuest,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (excludeGuest && userId == GuestAccount.Id)
        {
            return null;
        }

        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user == null)
        {
            return null;
        }

        var statistics = await LoadUserStatisticsAsync(userId, cancellationToken);
        var results = await _raceStatisticsQueries.GetProfileResultsByUserIdAsync(userId, cancellationToken);
        var leaderboardRank = await _bestLeaderboardRankFinder.FindAsync(userId, results, cancellationToken);
        var history = _raceHistorySummarizer.Summarize(results);
        var skillLevel = _skillLevelClassifier.Classify(
            statistics.TotalRaces,
            statistics.AverageTypingSpeed,
            statistics.AverageAccuracy);

        return (user, statistics, skillLevel, history, leaderboardRank);
    }

    private async Task<UserStatisticsDto> LoadUserStatisticsAsync(Guid userId, CancellationToken cancellationToken)
    {
        var statistics = await _raceStatisticsQueries.GetStatisticsByUserIdAsync(userId, cancellationToken);
        if (statistics == null)
        {
            return new UserStatisticsDto(
                userId,
                TotalRaces: 0,
                AverageTypingSpeed: 0.0,
                AverageAccuracy: 0.0,
                BestTypingSpeed: 0.0,
                BestAccuracy: 0.0,
                BestCompletionTime: null,
                TotalMistakes: 0,
                FirstRaceDate: null,
                LastRaceDate: null
            );
        }

        return new UserStatisticsDto(
            userId,
            statistics.TotalRaces,
            statistics.AverageTypingSpeed,
            statistics.AverageAccuracy,
            statistics.BestTypingSpeed,
            statistics.BestAccuracy,
            statistics.BestCompletionTime,
            statistics.TotalMistakes,
            statistics.FirstRaceDate,
            statistics.LastRaceDate
        );
    }
}
