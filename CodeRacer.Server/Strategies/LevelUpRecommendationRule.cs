using CodeRacer.Server.Dtos;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;

namespace CodeRacer.Server.Strategies;

/// <summary>
/// Recommends stepping up to a harder difficulty in a language once the player has
/// mastered a lower difficulty (at least <see cref="MinRacesForEvaluation"/> races with
/// average accuracy >= <see cref="MasteryAccuracyThreshold"/> and speed >= <see cref="MasterySpeedThreshold"/>).
/// Bases the step-up on the highest mastered difficulty per language.
/// </summary>
public sealed class LevelUpRecommendationRule : IRecommendationRule
{
    public const int MinRacesForEvaluation = 2;
    public const double MasteryAccuracyThreshold = 95.0;
    public const double MasterySpeedThreshold = 50.0;

    public int Priority => 20;

    public void Apply(RecommendationContext context, int maxToAdd)
    {
        if (context.IsNewUser || maxToAdd <= 0 || !context.HasRoom)
        {
            return;
        }

        var masteredByLanguage = context.MatchedRaces
            .GroupBy(race => (race.Snippet.Language, race.Snippet.Difficulty))
            .Where(group => group.Count() >= MinRacesForEvaluation)
            .Select(group => new
            {
                group.Key.Language,
                group.Key.Difficulty,
                AverageAccuracy = group.Average(race => race.Result.Accuracy),
                AverageSpeed = group.Average(race => race.Result.TypingSpeed)
            })
            .Where(group =>
                group.AverageAccuracy >= MasteryAccuracyThreshold
                && group.AverageSpeed >= MasterySpeedThreshold)
            .GroupBy(group => group.Language)
            .Select(languageGroup => languageGroup
                .OrderByDescending(group => group.Difficulty)
                .First())
            .Where(group => group.Difficulty < Difficulty.Hard)
            .OrderByDescending(group => group.AverageSpeed)
            .ThenByDescending(group => group.AverageAccuracy)
            .ThenBy(group => group.Language)
            .ThenBy(group => group.Difficulty)
            .ToList();

        var added = 0;
        foreach (var mastered in masteredByLanguage)
        {
            if (added >= maxToAdd || !context.HasRoom)
            {
                return;
            }

            var nextSnippet = context.OrderedSnippets
                .Where(snippet =>
                    snippet.Language == mastered.Language
                    && snippet.Difficulty > mastered.Difficulty
                    && !context.IsUsed(snippet.Id))
                .OrderBy(snippet => snippet.Difficulty)
                .ThenBy(snippet => context.AttemptsBySnippet.GetValueOrDefault(snippet.Id, 0))
                .ThenBy(snippet => snippet.Id)
                .FirstOrDefault();

            if (nextSnippet is null)
            {
                continue;
            }

            if (context.TryAdd(
                nextSnippet,
                RecommendationCategory.LevelUp,
                FormattableString.Invariant($"You average {mastered.AverageSpeed:F0} WPM at {mastered.AverageAccuracy:F1}% accuracy in {mastered.Language} ({mastered.Difficulty}) — ready to step up to {nextSnippet.Difficulty}.")))
            {
                added++;
            }
        }
    }
}
