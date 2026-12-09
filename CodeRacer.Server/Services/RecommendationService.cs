using CodeRacer.Server.Dtos;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;

namespace CodeRacer.Server.Services;

/// <summary>
/// Builds personalized typing challenge recommendations by analyzing a user's past race results
/// against the available code snippets.
/// <para>
/// Recommendations are prioritized deterministically:
/// 1. Starter challenges for players with no race history.
/// 2. Accuracy practice for areas where average accuracy is below <see cref="LowAccuracyThreshold"/>.
/// 3. Level-up challenges when a player has mastered a lower difficulty in a language.
/// 4. Exploration of untried programming languages and topics.
/// 5. Speed practice on the player's slowest completed snippets to fill remaining slots.
/// </para>
/// </summary>
public sealed class RecommendationService(
    IRaceResultRepository raceResultRepository,
    ICodeSnippetProvider snippetProvider) : IRecommendationService
{
    public const int DefaultLimit = 3;
    public const int MaxLimit = 10;
    public const int MinRacesForEvaluation = 2;
    public const double LowAccuracyThreshold = 90.0;
    public const double MasteryAccuracyThreshold = 95.0;
    public const double MasterySpeedThreshold = 50.0;

    private readonly IRaceResultRepository _raceResultRepository = raceResultRepository;
    private readonly ICodeSnippetProvider _snippetProvider = snippetProvider;

    public async Task<IReadOnlyList<ChallengeRecommendationDto>> GetRecommendationsAsync(
        Guid userId,
        int limit,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (limit is < 1 or > MaxLimit)
        {
            throw new ArgumentOutOfRangeException(
                nameof(limit),
                limit,
                $"Limit must be between 1 and {MaxLimit}.");
        }

        var snippets = await _snippetProvider.GetSnippetsAsync(language: null, cancellationToken);
        if (snippets.Count == 0)
        {
            return [];
        }

        // Deterministic ordering so ties are always resolved predictably.
        var orderedSnippets = snippets
            .OrderBy(snippet => snippet.Difficulty)
            .ThenBy(snippet => snippet.Language)
            .ThenBy(snippet => snippet.ProgrammingConcept, StringComparer.OrdinalIgnoreCase)
            .ThenBy(snippet => snippet.Id)
            .ToList();

        var snippetsById = orderedSnippets.ToDictionary(snippet => snippet.Id);

        // Awaited sequentially because both repositories share the scoped DbContext.
        var results = await _raceResultRepository.GetByUserIdAsync(userId, cancellationToken);

        var matchedRaces = results
            .Where(result => snippetsById.ContainsKey(result.CodeSnippetId))
            .Select(result => new MatchedRace(result, snippetsById[result.CodeSnippetId]))
            .ToList();

        if (matchedRaces.Count == 0)
        {
            return BuildStarterRecommendations(orderedSnippets, limit);
        }

        var recommendations = new List<ChallengeRecommendationDto>(limit);
        var usedSnippetIds = new HashSet<Guid>();
        var attemptsBySnippet = matchedRaces
            .GroupBy(race => race.Snippet.Id)
            .ToDictionary(group => group.Key, group => group.Count());

        AddAccuracyPracticeRecommendations(matchedRaces, orderedSnippets, recommendations, usedSnippetIds, limit);
        AddLevelUpRecommendations(matchedRaces, orderedSnippets, attemptsBySnippet, recommendations, usedSnippetIds, limit);
        AddExplorationRecommendations(matchedRaces, orderedSnippets, recommendations, usedSnippetIds, limit);
        AddSpeedPracticeRecommendations(matchedRaces, recommendations, usedSnippetIds, limit);

        return recommendations;
    }

    private static IReadOnlyList<ChallengeRecommendationDto> BuildStarterRecommendations(
        IReadOnlyList<CodeSnippet> orderedSnippets,
        int limit)
    {
        var recommendations = new List<ChallengeRecommendationDto>(limit);
        var usedSnippetIds = new HashSet<Guid>();
        var usedLanguages = new HashSet<ProgrammingLanguage>();

        // First pass: pick one easiest snippet per distinct language for variety.
        foreach (var snippet in orderedSnippets)
        {
            if (recommendations.Count >= limit)
            {
                break;
            }

            if (usedLanguages.Add(snippet.Language) && usedSnippetIds.Add(snippet.Id))
            {
                recommendations.Add(CreateDto(
                    snippet,
                    RecommendationCategory.Starter,
                    $"Great starter challenge to establish your baseline in {snippet.Language} ({snippet.ProgrammingConcept})."));
            }
        }

        // Second pass: fill any remaining slots with the easiest unused snippets.
        foreach (var snippet in orderedSnippets)
        {
            if (recommendations.Count >= limit)
            {
                break;
            }

            if (usedSnippetIds.Add(snippet.Id))
            {
                recommendations.Add(CreateDto(
                    snippet,
                    RecommendationCategory.Starter,
                    $"Build your baseline in {snippet.Language} ({snippet.Difficulty}, {snippet.ProgrammingConcept})."));
            }
        }

        return recommendations;
    }

    private static void AddAccuracyPracticeRecommendations(
        IReadOnlyList<MatchedRace> matchedRaces,
        IReadOnlyList<CodeSnippet> orderedSnippets,
        List<ChallengeRecommendationDto> recommendations,
        HashSet<Guid> usedSnippetIds,
        int limit)
    {
        if (recommendations.Count >= limit)
        {
            return;
        }

        var weakGroups = matchedRaces
            .GroupBy(race => (
                race.Snippet.Language,
                race.Snippet.Difficulty,
                Topic: NormalizeTopic(race.Snippet.ProgrammingConcept)))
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

        foreach (var weakGroup in weakGroups)
        {
            if (recommendations.Count >= limit)
            {
                break;
            }

            var snippet = orderedSnippets.FirstOrDefault(s =>
                    s.Id == weakGroup.WeakestSnippetId && !usedSnippetIds.Contains(s.Id))
                ?? orderedSnippets.FirstOrDefault(s =>
                    s.Language == weakGroup.Language
                    && s.Difficulty == weakGroup.Difficulty
                    && NormalizeTopic(s.ProgrammingConcept) == weakGroup.Topic
                    && !usedSnippetIds.Contains(s.Id));

            if (snippet is null || !usedSnippetIds.Add(snippet.Id))
            {
                continue;
            }

            recommendations.Add(CreateDto(
                snippet,
                RecommendationCategory.AccuracyPractice,
                FormattableString.Invariant($"Your average accuracy in {snippet.Language} ({snippet.Difficulty}, {weakGroup.DisplayTopic}) is {weakGroup.AverageAccuracy:F1}% — practice for cleaner typing.")));

            // At most one accuracy-practice slot so the list stays diverse across categories.
            break;
        }
    }

    private static void AddLevelUpRecommendations(
        IReadOnlyList<MatchedRace> matchedRaces,
        IReadOnlyList<CodeSnippet> orderedSnippets,
        IReadOnlyDictionary<Guid, int> attemptsBySnippet,
        List<ChallengeRecommendationDto> recommendations,
        HashSet<Guid> usedSnippetIds,
        int limit)
    {
        if (recommendations.Count >= limit)
        {
            return;
        }

        var masteredPairs = matchedRaces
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

        foreach (var mastered in masteredPairs)
        {
            if (recommendations.Count >= limit)
            {
                break;
            }

            var nextSnippet = orderedSnippets
                .Where(snippet =>
                    snippet.Language == mastered.Language
                    && snippet.Difficulty > mastered.Difficulty
                    && !usedSnippetIds.Contains(snippet.Id))
                .OrderBy(snippet => snippet.Difficulty)
                .ThenBy(snippet => attemptsBySnippet.GetValueOrDefault(snippet.Id, 0))
                .ThenBy(snippet => snippet.Id)
                .FirstOrDefault();

            if (nextSnippet is null || !usedSnippetIds.Add(nextSnippet.Id))
            {
                continue;
            }

            recommendations.Add(CreateDto(
                nextSnippet,
                RecommendationCategory.LevelUp,
                FormattableString.Invariant($"You average {mastered.AverageSpeed:F0} WPM at {mastered.AverageAccuracy:F1}% accuracy in {mastered.Language} ({mastered.Difficulty}) — ready to step up to {nextSnippet.Difficulty}.")));

            break;
        }
    }

    private static void AddExplorationRecommendations(
        IReadOnlyList<MatchedRace> matchedRaces,
        IReadOnlyList<CodeSnippet> orderedSnippets,
        List<ChallengeRecommendationDto> recommendations,
        HashSet<Guid> usedSnippetIds,
        int limit)
    {
        var racedLanguages = matchedRaces
            .Select(race => race.Snippet.Language)
            .ToHashSet();

        var racedTopics = matchedRaces
            .Select(race => (race.Snippet.Language, Topic: NormalizeTopic(race.Snippet.ProgrammingConcept)))
            .ToHashSet();

        var racedSnippetIds = matchedRaces
            .Select(race => race.Snippet.Id)
            .ToHashSet();

        // Prefer untried languages first (one snippet per new language).
        var recommendedLanguages = new HashSet<ProgrammingLanguage>();
        foreach (var snippet in orderedSnippets)
        {
            if (recommendations.Count >= limit)
            {
                return;
            }

            if (!racedLanguages.Contains(snippet.Language)
                && recommendedLanguages.Add(snippet.Language)
                && usedSnippetIds.Add(snippet.Id))
            {
                recommendations.Add(CreateDto(
                    snippet,
                    RecommendationCategory.ExploreNew,
                    $"You haven't raced in {snippet.Language} yet — try {snippet.ProgrammingConcept} ({snippet.Difficulty})."));
            }
        }

        // Next, suggest untried topics in languages the player already uses.
        foreach (var snippet in orderedSnippets)
        {
            if (recommendations.Count >= limit)
            {
                return;
            }

            if (racedLanguages.Contains(snippet.Language)
                && !racedTopics.Contains((snippet.Language, NormalizeTopic(snippet.ProgrammingConcept)))
                && usedSnippetIds.Add(snippet.Id))
            {
                recommendations.Add(CreateDto(
                    snippet,
                    RecommendationCategory.ExploreNew,
                    $"Explore a new topic: {snippet.ProgrammingConcept} in {snippet.Language} ({snippet.Difficulty})."));
            }
        }

        // Finally, suggest any remaining untried snippets.
        foreach (var snippet in orderedSnippets)
        {
            if (recommendations.Count >= limit)
            {
                return;
            }

            if (!racedSnippetIds.Contains(snippet.Id) && usedSnippetIds.Add(snippet.Id))
            {
                recommendations.Add(CreateDto(
                    snippet,
                    RecommendationCategory.ExploreNew,
                    $"Try a new {snippet.Language} ({snippet.Difficulty}) snippet on {snippet.ProgrammingConcept}."));
            }
        }
    }

    private static void AddSpeedPracticeRecommendations(
        IReadOnlyList<MatchedRace> matchedRaces,
        List<ChallengeRecommendationDto> recommendations,
        HashSet<Guid> usedSnippetIds,
        int limit)
    {
        if (recommendations.Count >= limit)
        {
            return;
        }

        var slowestSnippets = matchedRaces
            .GroupBy(race => race.Snippet.Id)
            .Select(group => new
            {
                group.First().Snippet,
                AverageSpeed = group.Average(race => race.Result.TypingSpeed)
            })
            .OrderBy(group => group.AverageSpeed)
            .ThenBy(group => group.Snippet.Id)
            .ToList();

        foreach (var entry in slowestSnippets)
        {
            if (recommendations.Count >= limit)
            {
                break;
            }

            if (usedSnippetIds.Add(entry.Snippet.Id))
            {
                recommendations.Add(CreateDto(
                    entry.Snippet,
                    RecommendationCategory.SpeedPractice,
                    FormattableString.Invariant($"Your average speed on {entry.Snippet.Language} ({entry.Snippet.Difficulty}, {entry.Snippet.ProgrammingConcept}) is {entry.AverageSpeed:F0} WPM — try beating your pace.")));
            }
        }
    }

    private static string NormalizeTopic(string topic) =>
        topic.Trim().ToLowerInvariant();

    private static ChallengeRecommendationDto CreateDto(
        CodeSnippet snippet,
        RecommendationCategory category,
        string reason) =>
        new(
            snippet.Id,
            snippet.Language,
            snippet.Difficulty,
            snippet.ProgrammingConcept,
            category,
            reason);

    private sealed record MatchedRace(RaceResult Result, CodeSnippet Snippet);
}
