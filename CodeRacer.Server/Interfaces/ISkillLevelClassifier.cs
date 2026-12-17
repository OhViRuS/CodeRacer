namespace CodeRacer.Server.Interfaces;

/// <summary>Names a player's skill level from their race figures.</summary>
public interface ISkillLevelClassifier
{
    string Classify(int totalRaces, double averageTypingSpeed, double averageAccuracy);
}
