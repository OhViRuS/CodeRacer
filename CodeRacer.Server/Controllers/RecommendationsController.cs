using CodeRacer.Server.Dtos;
using CodeRacer.Server.Extensions;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CodeRacer.Server.Controllers;

/// <summary>
/// Returns personalized typing challenge recommendations for the signed-in user.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class RecommendationsController(IRecommendationService recommendationService) : ControllerBase
{
    private readonly IRecommendationService _recommendationService = recommendationService;

    /// <summary>
    /// Gets personalized typing challenge recommendations for the authenticated user.
    /// Returns 200 (OK) with up to <paramref name="limit"/> recommendations,
    /// 400 (Bad Request) if <paramref name="limit"/> is out of range,
    /// 401 (Unauthorized) if not authenticated.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ChallengeRecommendationDto>>> Get(
        [FromQuery] int limit = RecommendationService.DefaultLimit,
        CancellationToken cancellationToken = default)
    {
        if (!User.TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        if (limit is < 1 or > RecommendationService.MaxLimit)
        {
            return BadRequest($"Limit must be between 1 and {RecommendationService.MaxLimit}.");
        }

        var recommendations = await _recommendationService.GetRecommendationsAsync(userId, limit, cancellationToken);
        return Ok(recommendations);
    }
}
