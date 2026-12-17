using CodeRacer.Server.Dtos;
using CodeRacer.Server.Models;

namespace CodeRacer.Server.Interfaces;

/// <summary>
/// Turns a player's race history (newest first) into the profile's history sections:
/// the progress trend, per-language figures and the most recent results.
/// </summary>
public interface IRaceHistorySummarizer
{
    RaceHistorySummary Summarize(IReadOnlyList<RaceResult> resultsNewestFirst);
}

public sealed record RaceHistorySummary(
    IReadOnlyList<ProfileTrendPointDto> Trend,
    IReadOnlyList<ProfileLanguageStatsDto> LanguageStats,
    IReadOnlyList<RaceResultDto> RecentResults);
