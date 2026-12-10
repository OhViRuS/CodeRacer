using CodeRacer.Server.Dtos;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;

namespace CodeRacer.Server.Strategies;

/// <summary>
/// Recommends starter challenges for players with no race history.
/// Prefers one Easy snippet per distinct language first, then fills remaining slots
/// in ascending difficulty order so Hard snippets are never offered ahead of Easy ones.
/// </summary>
public sealed class StarterRecommendationRule : IRecommendationRule
{
    public int Priority => 0;

    public void Apply(RecommendationContext context, int maxToAdd)
    {
        if (!context.IsNewUser || maxToAdd <= 0)
        {
            return;
        }

        var added = 0;
        var usedLanguages = new HashSet<ProgrammingLanguage>();

        // First pass: pick one Easy snippet per distinct language for friendly variety.
        foreach (var snippet in context.OrderedSnippets)
        {
            if (added >= maxToAdd || !context.HasRoom)
            {
                return;
            }

            if (snippet.Difficulty == Difficulty.Easy
                && !usedLanguages.Contains(snippet.Language)
                && context.TryAdd(
                    snippet,
                    RecommendationCategory.Starter,
                    $"Great starter challenge to establish your baseline in {snippet.Language} ({snippet.ProgrammingConcept})."))
            {
                usedLanguages.Add(snippet.Language);
                added++;
            }
        }

        // Second pass: fill any remaining slots in ascending difficulty order (Easy -> Medium -> Hard).
        foreach (var snippet in context.OrderedSnippets)
        {
            if (added >= maxToAdd || !context.HasRoom)
            {
                return;
            }

            var reason = snippet.Difficulty == Difficulty.Easy
                ? $"Build your baseline in {snippet.Language} ({snippet.Difficulty}, {snippet.ProgrammingConcept})."
                : $"Try this {snippet.Language} ({snippet.Difficulty}, {snippet.ProgrammingConcept}) challenge to start building your history.";

            if (context.TryAdd(snippet, RecommendationCategory.Starter, reason))
            {
                added++;
            }
        }
    }
}
