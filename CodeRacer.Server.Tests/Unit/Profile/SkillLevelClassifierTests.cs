using CodeRacer.Server.Services.Profile;

namespace CodeRacer.Server.Tests.Unit.Profile;

public class SkillLevelClassifierTests
{
    private readonly SkillLevelClassifier _classifier = new();

    [Theory]
    [InlineData(0, 0, 0, SkillLevelClassifier.Unrated)]
    [InlineData(1, 200, 100, SkillLevelClassifier.GettingStarted)]
    [InlineData(SkillLevelClassifier.RacesBeforeRating - 1, 200, 100, SkillLevelClassifier.GettingStarted)]
    [InlineData(SkillLevelClassifier.RacesBeforeRating, 60, 95, SkillLevelClassifier.Advanced)]
    [InlineData(20, 59.9, 99, SkillLevelClassifier.Intermediate)]
    [InlineData(20, 100, 94.9, SkillLevelClassifier.Intermediate)]
    [InlineData(20, 35, 90, SkillLevelClassifier.Intermediate)]
    [InlineData(20, 34.9, 99, SkillLevelClassifier.Beginner)]
    [InlineData(20, 100, 89.9, SkillLevelClassifier.Beginner)]
    public void Classify_UsesRaceCountThenSpeedAndAccuracyTogether(
        int totalRaces,
        double averageTypingSpeed,
        double averageAccuracy,
        string expected)
    {
        Assert.Equal(expected, _classifier.Classify(totalRaces, averageTypingSpeed, averageAccuracy));
    }
}
