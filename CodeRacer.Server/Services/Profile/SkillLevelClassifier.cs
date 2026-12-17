using CodeRacer.Server.Interfaces;

namespace CodeRacer.Server.Services.Profile;

/// <summary>
/// Skill levels used on the profile. Fewer than <see cref="RacesBeforeRating"/> races gives
/// "Getting started"; after that, speed and accuracy together decide the level.
/// </summary>
public sealed class SkillLevelClassifier : ISkillLevelClassifier
{
    public const int RacesBeforeRating = 5;

    public const string Unrated = "Unrated";
    public const string GettingStarted = "Getting started";
    public const string Beginner = "Beginner";
    public const string Intermediate = "Intermediate";
    public const string Advanced = "Advanced";

    public string Classify(int totalRaces, double averageTypingSpeed, double averageAccuracy) =>
        totalRaces switch
        {
            <= 0 => Unrated,
            < RacesBeforeRating => GettingStarted,
            _ when averageAccuracy >= 95 && averageTypingSpeed >= 60 => Advanced,
            _ when averageAccuracy >= 90 && averageTypingSpeed >= 35 => Intermediate,
            _ => Beginner
        };
}
