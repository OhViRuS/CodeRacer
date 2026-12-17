using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using CodeRacer.Server.Services.Profile;
using NSubstitute;

namespace CodeRacer.Server.Tests.Unit.Profile;

public class RaceHistorySummarizerTests
{
    private static readonly DateTime Start = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private readonly ISkillLevelClassifier _classifier = Substitute.For<ISkillLevelClassifier>();
    private readonly RaceHistorySummarizer _summarizer;

    public RaceHistorySummarizerTests()
    {
        _classifier.Classify(Arg.Any<int>(), Arg.Any<double>(), Arg.Any<double>()).Returns("Level");
        _summarizer = new RaceHistorySummarizer(_classifier);
    }

    // Results newest first, like the repository returns them.
    private static List<RaceResult> History(int count, ProgrammingLanguage? language = ProgrammingLanguage.Python) =>
        Enumerable.Range(0, count)
            .Select(index => new RaceResult
            {
                Id = Guid.NewGuid(),
                UserId = Guid.NewGuid(),
                TypingSpeed = 40 + index,
                Accuracy = 90,
                CreatedAt = Start.AddMinutes(-index),
                CodeSnippet = language is null
                    ? null
                    : new CodeSnippet { Language = language.Value, Difficulty = Difficulty.Easy }
            })
            .ToList();

    [Fact]
    public void Summarize_TrendShowsTheLatestRacesOldestFirst()
    {
        var history = History(20);

        var summary = _summarizer.Summarize(history);

        Assert.Equal(RaceHistorySummarizer.TrendPointCount, summary.Trend.Count);
        Assert.Equal(history[RaceHistorySummarizer.TrendPointCount - 1].CreatedAt, summary.Trend[0].Date);
        Assert.Equal(history[0].CreatedAt, summary.Trend[^1].Date);
        Assert.True(summary.Trend.Zip(summary.Trend.Skip(1)).All(pair => pair.First.Date < pair.Second.Date));
    }

    [Fact]
    public void Summarize_RecentResultsAreTheNewestTenInOrder()
    {
        var history = History(12);

        var summary = _summarizer.Summarize(history);

        Assert.Equal(RaceHistorySummarizer.RecentResultCount, summary.RecentResults.Count);
        Assert.Equal(history.Take(10).Select(result => result.Id), summary.RecentResults.Select(result => result.Id));
    }

    [Fact]
    public void Summarize_GroupsByLanguageMostRacedFirstAndClassifiesEach()
    {
        var history = History(3, ProgrammingLanguage.Python)
            .Concat(History(1, ProgrammingLanguage.CSharp))
            .ToList();

        var summary = _summarizer.Summarize(history);

        Assert.Equal(["Python", "CSharp"], summary.LanguageStats.Select(stat => stat.Language));
        var python = summary.LanguageStats[0];
        Assert.Equal(3, python.Races);
        Assert.Equal(41, python.AverageTypingSpeed);
        Assert.Equal("Level", python.SkillLevel);
        _classifier.Received(1).Classify(3, 41, 90);
        _classifier.Received(1).Classify(1, 40, 90);
    }

    [Fact]
    public void Summarize_LeavesRacesOnDeletedSnippetsOutOfTheLanguageFigures()
    {
        var history = History(2, language: null);

        var summary = _summarizer.Summarize(history);

        Assert.Empty(summary.LanguageStats);
        Assert.Equal(2, summary.RecentResults.Count);
        Assert.Equal(2, summary.Trend.Count);
    }

    [Fact]
    public void Summarize_EmptyHistoryGivesEmptySections()
    {
        var summary = _summarizer.Summarize([]);

        Assert.Empty(summary.Trend);
        Assert.Empty(summary.LanguageStats);
        Assert.Empty(summary.RecentResults);
    }
}
