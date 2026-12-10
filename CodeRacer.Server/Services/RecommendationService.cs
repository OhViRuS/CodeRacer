using CodeRacer.Server.Dtos;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using CodeRacer.Server.Strategies;

namespace CodeRacer.Server.Services;

/// <summary>
/// Builds personalized typing challenge recommendations by evaluating an ordered set of
/// <see cref="IRecommendationRule"/> strategies against the user's past race results and
/// available code snippets.
/// </summary>
public sealed class RecommendationService(
    IRaceResultRepository raceResultRepository,
    ICodeSnippetProvider snippetProvider,
    IEnumerable<IRecommendationRule>? rules = null) : IRecommendationService
{
    private readonly IRaceResultRepository _raceResultRepository = raceResultRepository;
    private readonly ICodeSnippetProvider _snippetProvider = snippetProvider;
    private readonly IReadOnlyList<IRecommendationRule> _rules =
        (rules?.Any() == true ? rules : DefaultRules())
            .OrderBy(rule => rule.Priority)
            .ToList();

    public async Task<IReadOnlyList<ChallengeRecommendationDto>> GetRecommendationsAsync(
        Guid userId,
        int limit,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (limit is < 1 or > RecommendationLimits.MaxLimit)
        {
            throw new ArgumentOutOfRangeException(
                nameof(limit),
                limit,
                $"Limit must be between 1 and {RecommendationLimits.MaxLimit}.");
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

        var context = new RecommendationContext(orderedSnippets, matchedRaces, limit);

        // Primary pass: new users get starter challenges up to the limit; returning users get
        // at most one recommendation per rule so categories (including SpeedPractice) stay balanced.
        var primaryCap = context.IsNewUser ? limit : 1;
        foreach (var rule in _rules)
        {
            if (!context.HasRoom)
            {
                break;
            }

            rule.Apply(context, Math.Min(primaryCap, context.RemainingSlots));
        }

        // Secondary fill pass: if open slots remain, fill-eligible rules top up the list.
        if (context.HasRoom)
        {
            foreach (var rule in _rules.Where(rule => rule.CanFillRemaining))
            {
                if (!context.HasRoom)
                {
                    break;
                }

                rule.Apply(context, context.RemainingSlots);
            }
        }

        return context.Recommendations;
    }

    private static IEnumerable<IRecommendationRule> DefaultRules() =>
    [
        new StarterRecommendationRule(),
        new AccuracyPracticeRecommendationRule(),
        new LevelUpRecommendationRule(),
        new ExploreNewRecommendationRule(),
        new SpeedPracticeRecommendationRule()
    ];
}
