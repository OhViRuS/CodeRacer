using CodeRacer.Server.Dtos;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using CodeRacer.Server.Services;
using NSubstitute;

namespace CodeRacer.Server.Tests.Unit;

public class RecommendationServiceTests
{
    private readonly IRaceResultRepository _raceResultRepository = Substitute.For<IRaceResultRepository>();
    private readonly ICodeSnippetProvider _snippetProvider = Substitute.For<ICodeSnippetProvider>();
    private readonly RecommendationService _sut;
    private readonly Guid _userId = Guid.NewGuid();

    public RecommendationServiceTests()
    {
        _sut = new RecommendationService(_raceResultRepository, _snippetProvider);
    }

    [Fact]
    public async Task GetRecommendationsAsync_NoSnippetsAvailable_ReturnsEmpty()
    {
        _snippetProvider.GetSnippetsAsync(null, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<CodeSnippet>());

        var result = await _sut.GetRecommendationsAsync(_userId, 3, CancellationToken.None);

        Assert.Empty(result);
        await _raceResultRepository.DidNotReceive()
            .GetByUserIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(RecommendationService.MaxLimit + 1)]
    public async Task GetRecommendationsAsync_InvalidLimit_ThrowsArgumentOutOfRangeException(int invalidLimit)
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            _sut.GetRecommendationsAsync(_userId, invalidLimit, CancellationToken.None));

        await _snippetProvider.DidNotReceive()
            .GetSnippetsAsync(Arg.Any<ProgrammingLanguage?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetRecommendationsAsync_CancelledToken_ThrowsOperationCanceledExceptionWithoutQuerying()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            _sut.GetRecommendationsAsync(_userId, 3, cts.Token));

        await _snippetProvider.DidNotReceive()
            .GetSnippetsAsync(Arg.Any<ProgrammingLanguage?>(), Arg.Any<CancellationToken>());
        await _raceResultRepository.DidNotReceive()
            .GetByUserIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetRecommendationsAsync_NewUser_ReturnsStarterRecommendationsAcrossDistinctLanguages()
    {
        var pythonEasy1 = CreateSnippet(ProgrammingLanguage.Python, Difficulty.Easy, "Output");
        var pythonEasy2 = CreateSnippet(ProgrammingLanguage.Python, Difficulty.Easy, "Loops");
        var csharpEasy = CreateSnippet(ProgrammingLanguage.CSharp, Difficulty.Easy, "Output");
        var jsHard = CreateSnippet(ProgrammingLanguage.JavaScript, Difficulty.Hard, "Closures");

        SetupData([jsHard, pythonEasy2, csharpEasy, pythonEasy1], []);

        var result = await _sut.GetRecommendationsAsync(_userId, 3, CancellationToken.None);

        Assert.Equal(3, result.Count);
        Assert.All(result, rec => Assert.Equal(RecommendationCategory.Starter, rec.Category));
        Assert.Equal(3, result.Select(rec => rec.Language).Distinct().Count());
        // Easy snippets come before Hard snippets.
        Assert.Equal(Difficulty.Easy, result[0].Difficulty);
        Assert.Equal(Difficulty.Easy, result[1].Difficulty);
        Assert.Equal(ProgrammingLanguage.JavaScript, result[2].Language);
    }

    [Fact]
    public async Task GetRecommendationsAsync_NewUserWithMoreSlotsThanLanguages_FillsRemainingWithStarterSnippets()
    {
        var pythonEasy = CreateSnippet(ProgrammingLanguage.Python, Difficulty.Easy, "Output");
        var pythonMedium = CreateSnippet(ProgrammingLanguage.Python, Difficulty.Medium, "Loops");

        SetupData([pythonMedium, pythonEasy], []);

        var result = await _sut.GetRecommendationsAsync(_userId, 5, CancellationToken.None);

        Assert.Equal(2, result.Count);
        Assert.Equal([pythonEasy.Id, pythonMedium.Id], result.Select(rec => rec.SnippetId));
        Assert.All(result, rec => Assert.Equal(RecommendationCategory.Starter, rec.Category));
    }

    [Fact]
    public async Task GetRecommendationsAsync_LowAccuracyArea_PrioritizesAccuracyPractice()
    {
        var csharpLoops = CreateSnippet(ProgrammingLanguage.CSharp, Difficulty.Easy, "Loops");
        var pythonOutput = CreateSnippet(ProgrammingLanguage.Python, Difficulty.Easy, "Output");
        var cppOutput = CreateSnippet(ProgrammingLanguage.Cpp, Difficulty.Easy, "Output");

        SetupData(
            [csharpLoops, pythonOutput, cppOutput],
            [
                CreateRace(csharpLoops.Id, typingSpeed: 65, accuracy: 78.5, mistakes: 8),
                CreateRace(csharpLoops.Id, typingSpeed: 70, accuracy: 81.5, mistakes: 6),
                CreateRace(pythonOutput.Id, typingSpeed: 60, accuracy: 96.0, mistakes: 1)
            ]);

        var result = await _sut.GetRecommendationsAsync(_userId, 3, CancellationToken.None);

        Assert.Equal(3, result.Count);
        Assert.Equal(RecommendationCategory.AccuracyPractice, result[0].Category);
        Assert.Equal(csharpLoops.Id, result[0].SnippetId);
        Assert.Contains("80.0%", result[0].Reason);
        Assert.Equal(RecommendationCategory.ExploreNew, result[1].Category);
        Assert.Equal(cppOutput.Id, result[1].SnippetId);
    }

    [Fact]
    public async Task GetRecommendationsAsync_MasteredLowerDifficulty_RecommendsLevelUpToNextDifficulty()
    {
        var pythonEasy = CreateSnippet(ProgrammingLanguage.Python, Difficulty.Easy, "Output");
        var pythonMedium = CreateSnippet(ProgrammingLanguage.Python, Difficulty.Medium, "Loops");
        var pythonHard = CreateSnippet(ProgrammingLanguage.Python, Difficulty.Hard, "Recursion");
        var csharpEasy = CreateSnippet(ProgrammingLanguage.CSharp, Difficulty.Easy, "Output");

        SetupData(
            [pythonEasy, pythonMedium, pythonHard, csharpEasy],
            [
                CreateRace(pythonEasy.Id, typingSpeed: 64, accuracy: 98.0, mistakes: 0),
                CreateRace(pythonEasy.Id, typingSpeed: 70, accuracy: 96.0, mistakes: 1)
            ]);

        var result = await _sut.GetRecommendationsAsync(_userId, 3, CancellationToken.None);

        Assert.Equal(3, result.Count);
        Assert.Equal(RecommendationCategory.LevelUp, result[0].Category);
        Assert.Equal(pythonMedium.Id, result[0].SnippetId);
        Assert.Contains("Medium", result[0].Reason);
        Assert.Equal(RecommendationCategory.ExploreNew, result[1].Category);
        Assert.Equal(csharpEasy.Id, result[1].SnippetId);
    }

    [Fact]
    public async Task GetRecommendationsAsync_UntriedLanguageAndTopic_RecommendsExploreNewInPriorityOrder()
    {
        var pythonOutput = CreateSnippet(ProgrammingLanguage.Python, Difficulty.Easy, "Output");
        var pythonLoops = CreateSnippet(ProgrammingLanguage.Python, Difficulty.Easy, "Loops");
        var pythonOutput2 = CreateSnippet(ProgrammingLanguage.Python, Difficulty.Easy, "Output");
        var csharpOutput = CreateSnippet(ProgrammingLanguage.CSharp, Difficulty.Easy, "Output");

        // Raced Python Output with solid accuracy (92% >= 90%) but below mastery (92% < 95%).
        SetupData(
            [pythonOutput, pythonLoops, pythonOutput2, csharpOutput],
            [CreateRace(pythonOutput.Id, typingSpeed: 45, accuracy: 92.0, mistakes: 2)]);

        var result = await _sut.GetRecommendationsAsync(_userId, 3, CancellationToken.None);

        Assert.Equal(3, result.Count);
        Assert.All(result, rec => Assert.Equal(RecommendationCategory.ExploreNew, rec.Category));
        // Untried language first, then untried topic, then untried snippet in an existing topic.
        Assert.Equal([csharpOutput.Id, pythonLoops.Id, pythonOutput2.Id], result.Select(rec => rec.SnippetId));
    }

    [Fact]
    public async Task GetRecommendationsAsync_AllSnippetsMastered_FillsRemainingWithSpeedPracticeLowestWpmFirst()
    {
        var fastSnippet = CreateSnippet(ProgrammingLanguage.Python, Difficulty.Hard, "Output");
        var slowSnippet = CreateSnippet(ProgrammingLanguage.CSharp, Difficulty.Hard, "Output");
        var midSnippet = CreateSnippet(ProgrammingLanguage.Cpp, Difficulty.Hard, "Output");

        SetupData(
            [fastSnippet, slowSnippet, midSnippet],
            [
                CreateRace(fastSnippet.Id, typingSpeed: 95, accuracy: 99.0, mistakes: 0),
                CreateRace(slowSnippet.Id, typingSpeed: 42, accuracy: 96.0, mistakes: 1),
                CreateRace(midSnippet.Id, typingSpeed: 68, accuracy: 97.0, mistakes: 1)
            ]);

        var result = await _sut.GetRecommendationsAsync(_userId, 3, CancellationToken.None);

        Assert.Equal(3, result.Count);
        Assert.All(result, rec => Assert.Equal(RecommendationCategory.SpeedPractice, rec.Category));
        Assert.Equal([slowSnippet.Id, midSnippet.Id, fastSnippet.Id], result.Select(rec => rec.SnippetId));
    }

    [Fact]
    public async Task GetRecommendationsAsync_SingleRaceBelowEvaluationThreshold_DoesNotTriggerAccuracyPracticeOrLevelUp()
    {
        var csharpLoops = CreateSnippet(ProgrammingLanguage.CSharp, Difficulty.Easy, "Loops");
        var pythonEasy = CreateSnippet(ProgrammingLanguage.Python, Difficulty.Easy, "Output");
        var pythonMedium = CreateSnippet(ProgrammingLanguage.Python, Difficulty.Medium, "Loops");
        var cppOutput = CreateSnippet(ProgrammingLanguage.Cpp, Difficulty.Easy, "Output");

        // Only 1 race per group (< MinRacesForEvaluation): neither weak-area nor mastery should trigger.
        SetupData(
            [csharpLoops, pythonEasy, pythonMedium, cppOutput],
            [
                CreateRace(csharpLoops.Id, typingSpeed: 40, accuracy: 70.0, mistakes: 12),
                CreateRace(pythonEasy.Id, typingSpeed: 85, accuracy: 99.0, mistakes: 0)
            ]);

        var result = await _sut.GetRecommendationsAsync(_userId, 3, CancellationToken.None);

        Assert.DoesNotContain(result, rec => rec.Category == RecommendationCategory.AccuracyPractice);
        Assert.DoesNotContain(result, rec => rec.Category == RecommendationCategory.LevelUp);
        Assert.Equal(RecommendationCategory.ExploreNew, result[0].Category);
        Assert.Equal(cppOutput.Id, result[0].SnippetId);
    }

    [Fact]
    public async Task GetRecommendationsAsync_MasteredEasyAndMediumWithFasterEasy_RecommendsHardNotMedium()
    {
        var pythonEasy = CreateSnippet(ProgrammingLanguage.Python, Difficulty.Easy, "Output");
        var pythonMedium = CreateSnippet(ProgrammingLanguage.Python, Difficulty.Medium, "Loops");
        var pythonHard = CreateSnippet(ProgrammingLanguage.Python, Difficulty.Hard, "Recursion");

        // Mastered both Easy (faster WPM) and Medium: LevelUp must step up from Medium to Hard.
        SetupData(
            [pythonEasy, pythonMedium, pythonHard],
            [
                CreateRace(pythonEasy.Id, typingSpeed: 95, accuracy: 99.0, mistakes: 0),
                CreateRace(pythonEasy.Id, typingSpeed: 91, accuracy: 98.0, mistakes: 0),
                CreateRace(pythonMedium.Id, typingSpeed: 68, accuracy: 97.0, mistakes: 1),
                CreateRace(pythonMedium.Id, typingSpeed: 72, accuracy: 96.0, mistakes: 1)
            ]);

        var result = await _sut.GetRecommendationsAsync(_userId, 3, CancellationToken.None);

        Assert.Equal(RecommendationCategory.LevelUp, result[0].Category);
        Assert.Equal(pythonHard.Id, result[0].SnippetId);
        Assert.Equal(Difficulty.Hard, result[0].Difficulty);
        Assert.Contains("Hard", result[0].Reason);
    }

    [Fact]
    public async Task GetRecommendationsAsync_MasteredAllDifficultiesIncludingHard_DoesNotRecommendLevelUpForThatLanguage()
    {
        var pythonEasy = CreateSnippet(ProgrammingLanguage.Python, Difficulty.Easy, "Output");
        var pythonMedium = CreateSnippet(ProgrammingLanguage.Python, Difficulty.Medium, "Loops");
        var pythonHard = CreateSnippet(ProgrammingLanguage.Python, Difficulty.Hard, "Recursion");

        SetupData(
            [pythonEasy, pythonMedium, pythonHard],
            [
                CreateRace(pythonEasy.Id, typingSpeed: 95, accuracy: 99.0, mistakes: 0),
                CreateRace(pythonEasy.Id, typingSpeed: 93, accuracy: 98.0, mistakes: 0),
                CreateRace(pythonMedium.Id, typingSpeed: 75, accuracy: 97.0, mistakes: 1),
                CreateRace(pythonMedium.Id, typingSpeed: 77, accuracy: 97.0, mistakes: 1),
                CreateRace(pythonHard.Id, typingSpeed: 60, accuracy: 96.0, mistakes: 1),
                CreateRace(pythonHard.Id, typingSpeed: 62, accuracy: 96.0, mistakes: 1)
            ]);

        var result = await _sut.GetRecommendationsAsync(_userId, 3, CancellationToken.None);

        Assert.DoesNotContain(result, rec => rec.Category == RecommendationCategory.LevelUp);
        Assert.All(result, rec => Assert.Equal(RecommendationCategory.SpeedPractice, rec.Category));
    }

    [Fact]
    public async Task GetRecommendationsAsync_ExploreNew_PrioritizesUntriedTopicInRacedLanguageOverSecondTopicInUntriedLanguage()
    {
        var pythonOutput = CreateSnippet(ProgrammingLanguage.Python, Difficulty.Easy, "Output");
        var pythonLoops = CreateSnippet(ProgrammingLanguage.Python, Difficulty.Easy, "Loops");
        var csharpOutput = CreateSnippet(ProgrammingLanguage.CSharp, Difficulty.Easy, "Output");
        var csharpLoops = CreateSnippet(ProgrammingLanguage.CSharp, Difficulty.Easy, "Loops");

        // Raced Python Output (not weak, not mastered). C# is completely untried with 2 topics.
        SetupData(
            [pythonOutput, pythonLoops, csharpOutput, csharpLoops],
            [
                CreateRace(pythonOutput.Id, typingSpeed: 45, accuracy: 92.0, mistakes: 2),
                CreateRace(pythonOutput.Id, typingSpeed: 46, accuracy: 93.0, mistakes: 2)
            ]);

        var result = await _sut.GetRecommendationsAsync(_userId, 3, CancellationToken.None);

        Assert.Equal(3, result.Count);
        Assert.All(result, rec => Assert.Equal(RecommendationCategory.ExploreNew, rec.Category));
        // Pass 1 picks 1 snippet from untried C# (Loops sorts alphabetically before Output),
        // Pass 2 picks untried topic in already-raced Python (Loops) before C#'s second topic,
        // Pass 3 fills the final slot with the remaining untried C# snippet.
        Assert.Equal([csharpLoops.Id, pythonLoops.Id, csharpOutput.Id], result.Select(rec => rec.SnippetId));
    }

    [Fact]
    public async Task GetRecommendationsAsync_IgnoresResultsForDeletedSnippetsAndNeverDuplicatesSnippets()
    {
        var existingSnippet = CreateSnippet(ProgrammingLanguage.Python, Difficulty.Easy, "Output");
        var deletedSnippetId = Guid.NewGuid();

        // Only race result points to a deleted snippet -> treated as a new user.
        SetupData(
            [existingSnippet],
            [CreateRace(deletedSnippetId, typingSpeed: 30, accuracy: 50.0, mistakes: 15)]);

        var result = await _sut.GetRecommendationsAsync(_userId, 5, CancellationToken.None);

        var single = Assert.Single(result);
        Assert.Equal(existingSnippet.Id, single.SnippetId);
        Assert.Equal(RecommendationCategory.Starter, single.Category);
    }

    private void SetupData(IReadOnlyList<CodeSnippet> snippets, IReadOnlyList<RaceResult> raceResults)
    {
        _snippetProvider.GetSnippetsAsync(null, Arg.Any<CancellationToken>())
            .Returns(snippets);
        _raceResultRepository.GetByUserIdAsync(_userId, Arg.Any<CancellationToken>())
            .Returns(raceResults);
    }

    private static CodeSnippet CreateSnippet(
        ProgrammingLanguage language,
        Difficulty difficulty,
        string topic) =>
        new()
        {
            Id = Guid.NewGuid(),
            Language = language,
            Difficulty = difficulty,
            ProgrammingConcept = topic,
            CodeText = $"// {language} {difficulty} {topic}"
        };

    private RaceResult CreateRace(Guid snippetId, double typingSpeed, double accuracy, int mistakes) =>
        new(TimeSpan.FromSeconds(30), typingSpeed, accuracy)
        {
            UserId = _userId,
            CodeSnippetId = snippetId,
            Mistakes = mistakes
        };
}
