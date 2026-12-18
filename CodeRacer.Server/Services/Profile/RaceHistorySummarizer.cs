using CodeRacer.Server.Dtos;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;

namespace CodeRacer.Server.Services.Profile;

/// <summary>
/// Builds the profile's history sections from the races already loaded for the player, so
/// no extra queries are needed. Per-language skill levels come from the injected classifier.
/// </summary>
public sealed class RaceHistorySummarizer(ISkillLevelClassifier skillLevelClassifier) : IRaceHistorySummarizer
{
    public const int TrendPointCount = 15;
    public const int RecentResultCount = 10;

    private readonly ISkillLevelClassifier _skillLevelClassifier = skillLevelClassifier;

    public RaceHistorySummary Summarize(IReadOnlyList<RaceResult> resultsNewestFirst)
    {
        ArgumentNullException.ThrowIfNull(resultsNewestFirst);

        return new RaceHistorySummary(
            BuildTrend(resultsNewestFirst),
            BuildLanguageStats(resultsNewestFirst),
            BuildRecentResults(resultsNewestFirst));
    }

    // The latest races, oldest first so the chart reads left to right.
    private static List<ProfileTrendPointDto> BuildTrend(IReadOnlyList<RaceResult> results) =>
        results
            .Take(TrendPointCount)
            .OrderBy(result => result.CreatedAt)
            .Select(result => new ProfileTrendPointDto(
                result.CreatedAt,
                result.TypingSpeed,
                result.Accuracy))
            .ToList();

    // Races whose snippet was deleted have no language, so they are left out here.
    private List<ProfileLanguageStatsDto> BuildLanguageStats(IReadOnlyList<RaceResult> results) =>
        results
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
                    _skillLevelClassifier.Classify(races.Count, averageTypingSpeed, averageAccuracy));
            })
            .OrderByDescending(stat => stat.Races)
            .ToList();

    private static List<RaceResultDto> BuildRecentResults(IReadOnlyList<RaceResult> results) =>
        results
            .Take(RecentResultCount)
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
}
