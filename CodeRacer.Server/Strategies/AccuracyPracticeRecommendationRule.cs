using CodeRacer.Server.Dtos;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;

namespace CodeRacer.Server.Strategies;

/// <summary>
/// Recommends targeted practice for (Language, Difficulty, Topic) groups where a player
/// has completed at least <see cref="MinRacesForEvaluation"/> races with average accuracy
/// below <see cref="LowAccuracyThreshold"/>.
/// </summary>
public sealed class AccuracyPracticeRecommendationRule : IRecommendationRule
{
    public const int MinRacesForEvaluation = 2;
    public const double LowAccuracyThreshold = 90.0;

    public int Priority => 10;

    public void Apply(RecommendationContext context, int maxToAdd)
    {
        if (context.IsNewUser || maxToAdd <= 0 || !context.HasRoom)
        {
            return;
        }

        var weakGroups = context.MatchedRaces
            .GroupBy(race => (
                race.Snippet.Language,
                race.Snippet.Difficulty,
                Topic: RecommendationContext.NormalizeTopic(race.Snippet.ProgrammingConcept)))
            .Where(group => group.Count() >= MinRacesForEvaluation)
            .Select(group => new
            {
                group.Key.Language,
                group.Key.Difficulty,
                group.Key.Topic,
                DisplayTopic = group.First().Snippet.ProgrammingConcept,
                AverageAccuracy = group.Average(race => race.Result.Accuracy),
                AverageMistakes = group.Average(race => race.Result.Mistakes),
                WeakestSnippetId = group
                    .GroupBy(race => race.Snippet.Id)
                    .OrderBy(snippetGroup => snippetGroup.Average(race => race.Result.Accuracy))
                    .ThenByDescending(snippetGroup => snippetGroup.Average(race => race.Result.Mistakes))
                    .ThenBy(snippetGroup => snippetGroup.Key)
                    .First()
                    .Key
            })
            .Where(group => group.AverageAccuracy < LowAccuracyThreshold)
            .OrderBy(group => group.AverageAccuracy)
            .ThenByDescending(group => group.AverageMistakes)
            .ThenBy(group => group.Difficulty)
            .ThenBy(group => group.Language)
            .ThenBy(group => group.Topic, StringComparer.Ordinal)
            .ToList();

        var added = 0;
        foreach (var weakGroup in weakGroups)
        {
            if (added >= maxToAdd || !context.HasRoom)
            {
                return;
            }

            var snippet = context.OrderedSnippets.FirstOrDefault(s =>
                    s.Id == weakGroup.WeakestSnippetId && !context.IsUsed(s.Id))
                ?? context.OrderedSnippets.FirstOrDefault(s =>
                    s.Language == weakGroup.Language
                    && s.Difficulty == weakGroup.Difficulty
                    && RecommendationContext.NormalizeTopic(s.ProgrammingConcept) == weakGroup.Topic
                    && !context.IsUsed(s.Id));

            if (snippet is null)
            {
                continue;
            }

            if (context.TryAdd(
                snippet,
                RecommendationCategory.AccuracyPractice,
                FormattableString.Invariant($"Your average accuracy in {snippet.Language} ({snippet.Difficulty}, {weakGroup.DisplayTopic}) is {weakGroup.AverageAccuracy:F1}% — practice for cleaner typing.")))
            {
                added++;
            }
        }
    }
}
