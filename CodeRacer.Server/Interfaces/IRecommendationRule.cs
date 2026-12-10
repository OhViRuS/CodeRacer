using CodeRacer.Server.Strategies;

namespace CodeRacer.Server.Interfaces;

/// <summary>
/// Evaluates a single recommendation strategy against a user's race history and available snippets.
/// New recommendation categories can be added by registering additional implementations
/// without modifying <c>RecommendationService</c> (Open/Closed Principle).
/// </summary>
public interface IRecommendationRule
{
    /// <summary>Determines rule evaluation order (lower values run earlier).</summary>
    int Priority { get; }

    /// <summary>
    /// Whether this rule may run again in a secondary fill pass when primary rules leave open slots.
    /// </summary>
    bool CanFillRemaining => false;

    /// <summary>
    /// Appends up to <paramref name="maxToAdd"/> recommendations to <paramref name="context"/>.
    /// </summary>
    void Apply(RecommendationContext context, int maxToAdd);
}
