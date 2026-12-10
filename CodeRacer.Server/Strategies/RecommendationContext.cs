using CodeRacer.Server.Dtos;
using CodeRacer.Server.Models;

namespace CodeRacer.Server.Strategies;

/// <summary>
/// Pairs a user's recorded race result with the still-existing code snippet it belongs to.
/// </summary>
public sealed record MatchedRace(RaceResult Result, CodeSnippet Snippet);

/// <summary>
/// Shared per-request state passed through <see cref="Interfaces.IRecommendationRule"/> implementations
/// while building a recommendation response. Guarantees no duplicate snippet IDs
/// and enforces the requested result limit.
/// </summary>
public sealed class RecommendationContext
{
    public const int MinRacesForEvaluation = 2;

    private readonly List<ChallengeRecommendationDto> _recommendations;
    private readonly HashSet<Guid> _usedSnippetIds = [];

    public RecommendationContext(
        IReadOnlyList<CodeSnippet> orderedSnippets,
        IReadOnlyList<MatchedRace> matchedRaces,
        int limit)
    {
        OrderedSnippets = orderedSnippets;
        MatchedRaces = matchedRaces;
        Limit = limit;
        _recommendations = new List<ChallengeRecommendationDto>(limit);
        AttemptsBySnippet = matchedRaces
            .GroupBy(race => race.Snippet.Id)
            .ToDictionary(group => group.Key, group => group.Count());
    }

    public IReadOnlyList<CodeSnippet> OrderedSnippets { get; }
    public IReadOnlyList<MatchedRace> MatchedRaces { get; }
    public IReadOnlyDictionary<Guid, int> AttemptsBySnippet { get; }
    public int Limit { get; }
    public bool IsNewUser => MatchedRaces.Count == 0;
    public bool HasRoom => _recommendations.Count < Limit;
    public int RemainingSlots => Math.Max(0, Limit - _recommendations.Count);
    public IReadOnlyList<ChallengeRecommendationDto> Recommendations => _recommendations;

    public bool IsUsed(Guid snippetId) => _usedSnippetIds.Contains(snippetId);

    public bool TryAdd(CodeSnippet snippet, RecommendationCategory category, string reason)
    {
        if (!HasRoom || !_usedSnippetIds.Add(snippet.Id))
        {
            return false;
        }

        _recommendations.Add(new ChallengeRecommendationDto(
            snippet.Id,
            snippet.Language,
            snippet.Difficulty,
            snippet.ProgrammingConcept,
            category,
            reason));

        return true;
    }

    public static string NormalizeTopic(string topic) =>
        topic.Trim().ToLowerInvariant();
}
