using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using CodeRacer.Server.Services.Profile;
using NSubstitute;

namespace CodeRacer.Server.Tests.Unit.Profile;

public class BestLeaderboardRankFinderTests
{
    private static readonly Guid UserId = Guid.NewGuid();

    private readonly ILeaderboardQueries _repository = Substitute.For<ILeaderboardQueries>();
    private readonly BestLeaderboardRankFinder _finder;

    public BestLeaderboardRankFinderTests()
    {
        _repository
            .GetLeaderboardRankAsync(Arg.Any<LeaderboardQuery>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((int?)null);
        _finder = new BestLeaderboardRankFinder(_repository);
    }

    private static RaceResult RaceOn(ProgrammingLanguage language, Difficulty difficulty) =>
        new() { CodeSnippet = new CodeSnippet { Language = language, Difficulty = difficulty } };

    private void RankOn(LeaderboardSortBy sortBy, ProgrammingLanguage language, Difficulty difficulty, int rank) =>
        _repository
            .GetLeaderboardRankAsync(
                new LeaderboardQuery(sortBy, language, difficulty),
                UserId,
                Arg.Any<CancellationToken>())
            .Returns(rank);

    [Fact]
    public async Task FindAsync_ReturnsTheBestRankOverAllBoardsAndSortOrders()
    {
        RankOn(LeaderboardSortBy.TypingSpeed, ProgrammingLanguage.Python, Difficulty.Easy, 7);
        RankOn(LeaderboardSortBy.Accuracy, ProgrammingLanguage.CSharp, Difficulty.Hard, 3);
        RankOn(LeaderboardSortBy.TypingSpeed, ProgrammingLanguage.CSharp, Difficulty.Hard, 5);

        var best = await _finder.FindAsync(
            UserId,
            [RaceOn(ProgrammingLanguage.Python, Difficulty.Easy), RaceOn(ProgrammingLanguage.CSharp, Difficulty.Hard)],
            CancellationToken.None);

        Assert.Equal(3, best.Rank);
        Assert.Equal("Accuracy", best.SortBy);
        Assert.Equal("CSharp", best.Language);
        Assert.Equal("Hard", best.Difficulty);
    }

    [Fact]
    public async Task FindAsync_StopsLookingOnceTheRankIsFirst()
    {
        RankOn(LeaderboardSortBy.TypingSpeed, ProgrammingLanguage.Python, Difficulty.Easy, 1);

        var best = await _finder.FindAsync(
            UserId,
            [RaceOn(ProgrammingLanguage.Python, Difficulty.Easy), RaceOn(ProgrammingLanguage.Cpp, Difficulty.Medium)],
            CancellationToken.None);

        Assert.Equal(1, best.Rank);
        await _repository.Received(1).GetLeaderboardRankAsync(
            Arg.Any<LeaderboardQuery>(),
            UserId,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FindAsync_ChecksEachBoardOnceEvenWithManyRacesOnIt()
    {
        var races = Enumerable.Range(0, 5).Select(_ => RaceOn(ProgrammingLanguage.Python, Difficulty.Easy)).ToList();

        await _finder.FindAsync(UserId, races, CancellationToken.None);

        // One board, checked once per sort order.
        await _repository.Received(BestLeaderboardRankFinder.SortOrders.Count).GetLeaderboardRankAsync(
            Arg.Any<LeaderboardQuery>(),
            UserId,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FindAsync_NotRankedAnywherePointsAtTheFirstBoardRaced()
    {
        var best = await _finder.FindAsync(
            UserId,
            [RaceOn(ProgrammingLanguage.JavaScript, Difficulty.Medium)],
            CancellationToken.None);

        Assert.Null(best.Rank);
        Assert.Equal("TypingSpeed", best.SortBy);
        Assert.Equal("JavaScript", best.Language);
        Assert.Equal("Medium", best.Difficulty);
    }

    [Fact]
    public async Task FindAsync_WithoutRacesPointsAtTheDefaultBoardWithoutQuerying()
    {
        var best = await _finder.FindAsync(UserId, [new RaceResult { CodeSnippet = null }], CancellationToken.None);

        Assert.Null(best.Rank);
        Assert.Equal("Python", best.Language);
        Assert.Equal("Easy", best.Difficulty);
        await _repository.DidNotReceive().GetLeaderboardRankAsync(
            Arg.Any<LeaderboardQuery>(),
            Arg.Any<Guid>(),
            Arg.Any<CancellationToken>());
    }
}
