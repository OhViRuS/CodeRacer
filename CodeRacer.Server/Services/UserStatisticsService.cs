using CodeRacer.Server.Dtos;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;

namespace CodeRacer.Server.Services;

/// <summary>
/// Builds a user's statistics. The figures are aggregated by the database, so the cost
/// does not grow with the number of races (the shared guest account can have very many).
/// </summary>
public class UserStatisticsService(
    IUserRepository userRepository,
    IRaceResultRepository raceResultRepository) : IUserStatisticsService
{
    private readonly IUserRepository _userRepository = userRepository;
    private readonly IRaceResultRepository _raceResultRepository = raceResultRepository;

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
        cancellationToken.ThrowIfCancellationRequested();

        var user = await _userRepository.GetByIdAsync(userId, cancellationToken);
        if (user == null)
        {
            return null;
        }

        var statistics = await LoadUserStatisticsAsync(userId, cancellationToken);
        var results = await _raceResultRepository.GetProfileResultsByUserIdAsync(userId, cancellationToken);
        var bestLeaderboardRank = await GetBestLeaderboardRankAsync(
            userId,
            results,
            cancellationToken);

        var languageStats = results
            .Where(result => result.CodeSnippet != null)
            .GroupBy(result => result.CodeSnippet!.Language.ToString())
            .Select(group =>
            {
                var races = group.ToList();
                var averageTypingSpeed = races.Average(result => result.TypingSpeed);
                var averageAccuracy = races.Average(result => result.Accuracy);

                return new ProfileLanguageStatsDto(
                    group.Key,
                    races.Count,
                    averageTypingSpeed,
                    averageAccuracy,
                    DetermineSkillLevel(races.Count, averageTypingSpeed, averageAccuracy));
            })
            .OrderByDescending(stat => stat.Races)
            .ToList();

        var trend = results
            .Take(15)
            .OrderBy(result => result.CreatedAt)
            .Select(result => new ProfileTrendPointDto(
                result.CreatedAt,
                result.TypingSpeed,
                result.Accuracy))
            .ToList();

        var recentResults = results
            .Take(10)
            .Select(result => new RaceResultDto(
                result.Id,
                result.UserId,
                result.CodeSnippetId,
                result.CompletionTime,
                result.TypingSpeed,
                result.Accuracy,
                result.Mistakes,
                result.CreatedAt))
            .ToList();

        return new UserProfileDto(
            new UserDto(user.Id, user.UserName, user.Email, user.CreatedAt),
            statistics,
            DetermineSkillLevel(statistics),
            trend,
            languageStats,
            recentResults,
            bestLeaderboardRank);
    }

    private static string DetermineSkillLevel(UserStatisticsDto statistics) =>
        DetermineSkillLevel(
            statistics.TotalRaces,
            statistics.AverageTypingSpeed,
            statistics.AverageAccuracy);

    private static string DetermineSkillLevel(
        int totalRaces,
        double averageTypingSpeed,
        double averageAccuracy) =>
        totalRaces switch
        {
            0 => "Unrated",
            < 5 => "Getting started",
            _ when averageAccuracy >= 95 && averageTypingSpeed >= 60 => "Advanced",
            _ when averageAccuracy >= 90 && averageTypingSpeed >= 35 => "Intermediate",
            _ => "Beginner"
        };

    private async Task<ProfileLeaderboardRankDto> GetBestLeaderboardRankAsync(
        Guid userId,
        IReadOnlyList<RaceResult> results,
        CancellationToken cancellationToken)
    {
        var combinations = results
            .Where(result => result.CodeSnippet != null)
            .Select(result => (result.CodeSnippet!.Language, result.CodeSnippet.Difficulty))
            .Distinct()
            .ToList();

        if (combinations.Count == 0)
        {
            return new ProfileLeaderboardRankDto(
                null,
                LeaderboardSortBy.TypingSpeed.ToString(),
                ProgrammingLanguage.Python.ToString(),
                Difficulty.Easy.ToString(),
                null);
        }

        LeaderboardSortBy[] sortModes = [LeaderboardSortBy.TypingSpeed, LeaderboardSortBy.Accuracy];
        ProfileLeaderboardRankDto? bestPlacement = null;

        foreach (var (language, difficulty) in combinations)
        {
            foreach (var sortBy in sortModes)
            {
                var query = new LeaderboardQuery(sortBy, language, difficulty);
                var rank = await _raceResultRepository.GetLeaderboardRankAsync(
                    query,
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

        if (bestPlacement != null)
        {
            return bestPlacement;
        }

        var first = combinations[0];
        return new ProfileLeaderboardRankDto(
            null,
            LeaderboardSortBy.TypingSpeed.ToString(),
            first.Language.ToString(),
            first.Difficulty.ToString(),
            null);
    }

    private async Task<UserStatisticsDto> LoadUserStatisticsAsync(Guid userId, CancellationToken cancellationToken)
    {
        var statistics = await _raceResultRepository.GetStatisticsByUserIdAsync(userId, cancellationToken);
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
