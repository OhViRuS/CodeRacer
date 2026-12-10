using CodeRacer.Server.Dtos;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;

namespace CodeRacer.Server.Strategies;

/// <summary>
/// Recommends retrying the player's slowest completed snippets (lowest average WPM first)
/// so players can push their typing speed on familiar code.
/// </summary>
public sealed class SpeedPracticeRecommendationRule : IRecommendationRule
{
    public int Priority => 40;

    public bool CanFillRemaining => true;

    public void Apply(RecommendationContext context, int maxToAdd)
    {
        if (context.IsNewUser || maxToAdd <= 0 || !context.HasRoom)
        {
            return;
        }

        var slowestSnippets = context.MatchedRaces
            .GroupBy(race => race.Snippet.Id)
            .Select(group => new
            {
                group.First().Snippet,
                AverageSpeed = group.Average(race => race.Result.TypingSpeed)
            })
            .OrderBy(entry => entry.AverageSpeed)
            .ThenBy(entry => entry.Snippet.Id)
            .ToList();

        var added = 0;
        foreach (var entry in slowestSnippets)
        {
            if (added >= maxToAdd || !context.HasRoom)
            {
                return;
            }

            if (context.TryAdd(
                entry.Snippet,
                RecommendationCategory.SpeedPractice,
                FormattableString.Invariant($"Your average speed on {entry.Snippet.Language} ({entry.Snippet.Difficulty}, {entry.Snippet.ProgrammingConcept}) is {entry.AverageSpeed:F0} WPM — try beating your pace.")))
            {
                added++;
            }
        }
    }
}
