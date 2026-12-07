using CodeRacer.Server.Dtos;

namespace CodeRacer.Server.Interfaces;

/// <summary>
/// Generates personalized typing challenge recommendations from a user's race history
/// and the available code snippets.
/// </summary>
public interface IRecommendationService
{
    /// <summary>
    /// Returns up to <paramref name="limit"/> personalized challenge recommendations for <paramref name="userId"/>.
    /// </summary>
    Task<IReadOnlyList<ChallengeRecommendationDto>> GetRecommendationsAsync(
        Guid userId,
        int limit,
        CancellationToken cancellationToken);
}
