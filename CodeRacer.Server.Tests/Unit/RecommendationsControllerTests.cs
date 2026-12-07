using CodeRacer.Server.Controllers;
using CodeRacer.Server.Dtos;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using CodeRacer.Server.Services;
using CodeRacer.Server.Tests.TestDoubles;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace CodeRacer.Server.Tests.Unit;

public class RecommendationsControllerTests
{
    private readonly IRecommendationService _recommendationService = Substitute.For<IRecommendationService>();
    private readonly RecommendationsController _sut;

    public RecommendationsControllerTests()
    {
        _sut = new RecommendationsController(_recommendationService);
    }

    [Fact]
    public async Task Get_MissingUserIdClaim_ReturnsUnauthorized()
    {
        _sut.SignedOut();

        var actionResult = await _sut.Get();

        Assert.IsType<UnauthorizedResult>(actionResult.Result);
        await _recommendationService.DidNotReceive()
            .GetRecommendationsAsync(Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(RecommendationService.MaxLimit + 1)]
    public async Task Get_InvalidLimit_ReturnsBadRequestWithoutCallingService(int invalidLimit)
    {
        _sut.SignedInAs(Guid.NewGuid());

        var actionResult = await _sut.Get(limit: invalidLimit);

        Assert.IsType<BadRequestObjectResult>(actionResult.Result);
        await _recommendationService.DidNotReceive()
            .GetRecommendationsAsync(Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Get_ValidRequest_ReturnsOkAndForwardsLimitAndCancellationToken()
    {
        var userId = Guid.NewGuid();
        using var cts = new CancellationTokenSource();
        IReadOnlyList<ChallengeRecommendationDto> expected =
        [
            new(
                Guid.NewGuid(),
                ProgrammingLanguage.Python,
                Difficulty.Easy,
                "Output",
                RecommendationCategory.Starter,
                "Great starter challenge.")
        ];

        _sut.SignedInAs(userId);
        _recommendationService.GetRecommendationsAsync(userId, 5, cts.Token)
            .Returns(expected);

        var actionResult = await _sut.Get(limit: 5, cancellationToken: cts.Token);

        var okResult = Assert.IsType<OkObjectResult>(actionResult.Result);
        Assert.Same(expected, okResult.Value);
        await _recommendationService.Received(1)
            .GetRecommendationsAsync(userId, 5, cts.Token);
    }
}
