using System.Text.Json.Serialization;
using CodeRacer.Server.Models;

namespace CodeRacer.Server.Dtos;

public enum RecommendationCategory
{
    Starter,
    AccuracyPractice,
    SpeedPractice,
    LevelUp,
    ExploreNew
}

public record ChallengeRecommendationDto(
    Guid SnippetId,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] ProgrammingLanguage Language,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] Difficulty Difficulty,
    string Topic,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] RecommendationCategory Category,
    string Reason);
