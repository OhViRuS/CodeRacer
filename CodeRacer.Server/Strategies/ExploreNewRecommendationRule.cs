using CodeRacer.Server.Dtos;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;

namespace CodeRacer.Server.Strategies;

/// <summary>
/// Recommends untried content in priority order:
/// 1. One snippet per untried programming language.
/// 2. Untried topics in languages the player already uses.
/// 3. Any remaining untried snippets.
/// </summary>
public sealed class ExploreNewRecommendationRule : IRecommendationRule
{
    public int Priority => 30;

    public bool CanFillRemaining => true;

    public void Apply(RecommendationContext context, int maxToAdd)
    {
        if (context.IsNewUser || maxToAdd <= 0 || !context.HasRoom)
        {
            return;
        }

        var racedLanguages = context.MatchedRaces
            .Select(race => race.Snippet.Language)
            .ToHashSet();

        var racedTopics = context.MatchedRaces
            .Select(race => (race.Snippet.Language, Topic: RecommendationContext.NormalizeTopic(race.Snippet.ProgrammingConcept)))
            .ToHashSet();

        var racedSnippetIds = context.MatchedRaces
            .Select(race => race.Snippet.Id)
            .ToHashSet();

        // Languages already suggested as ExploreNew during an earlier pass should not repeat in pass 1.
        var recommendedLanguages = context.Recommendations
            .Where(rec => rec.Category == RecommendationCategory.ExploreNew)
            .Select(rec => rec.Language)
            .ToHashSet();

        var added = 0;

        // Pass 1: prefer untried languages first (one snippet per new language).
        foreach (var snippet in context.OrderedSnippets)
        {
            if (added >= maxToAdd || !context.HasRoom)
            {
                return;
            }

            if (!racedLanguages.Contains(snippet.Language)
                && !recommendedLanguages.Contains(snippet.Language)
                && context.TryAdd(
                    snippet,
                    RecommendationCategory.ExploreNew,
                    $"You haven't raced in {snippet.Language} yet — try {snippet.ProgrammingConcept} ({snippet.Difficulty})."))
            {
                recommendedLanguages.Add(snippet.Language);
                added++;
            }
        }

        // Pass 2: suggest untried topics in languages the player already uses.
        foreach (var snippet in context.OrderedSnippets)
        {
            if (added >= maxToAdd || !context.HasRoom)
            {
                return;
            }

            if (racedLanguages.Contains(snippet.Language)
                && !racedTopics.Contains((snippet.Language, RecommendationContext.NormalizeTopic(snippet.ProgrammingConcept)))
                && context.TryAdd(
                    snippet,
                    RecommendationCategory.ExploreNew,
                    $"Explore a new topic: {snippet.ProgrammingConcept} in {snippet.Language} ({snippet.Difficulty})."))
            {
                added++;
            }
        }

        // Pass 3: suggest any remaining untried snippets.
        foreach (var snippet in context.OrderedSnippets)
        {
            if (added >= maxToAdd || !context.HasRoom)
            {
                return;
            }

            if (!racedSnippetIds.Contains(snippet.Id)
                && context.TryAdd(
                    snippet,
                    RecommendationCategory.ExploreNew,
                    $"Try a new {snippet.Language} ({snippet.Difficulty}) snippet on {snippet.ProgrammingConcept}."))
            {
                added++;
            }
        }
    }
}
