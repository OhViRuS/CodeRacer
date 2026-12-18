namespace CodeRacer.Server.Dtos;

public record UserProfileDto(
    UserDto User,
    UserStatisticsDto Statistics,
    string SkillLevel,
    IReadOnlyList<ProfileTrendPointDto> Trend,
    IReadOnlyList<ProfileLanguageStatsDto> LanguageStats,
    IReadOnlyList<RaceResultDto> RecentResults,
    ProfileLeaderboardRankDto LeaderboardRank);

public record PublicUserProfileDto(
    PublicUserDto User,
    UserStatisticsDto Statistics,
    string SkillLevel,
    IReadOnlyList<ProfileTrendPointDto> Trend,
    IReadOnlyList<ProfileLanguageStatsDto> LanguageStats,
    IReadOnlyList<RaceResultDto> RecentResults,
    ProfileLeaderboardRankDto LeaderboardRank);

public record ProfileTrendPointDto(
    DateTime Date,
    double TypingSpeed,
    double Accuracy);

public record ProfileLanguageStatsDto(
    string Language,
    int Races,
    double AverageTypingSpeed,
    double AverageAccuracy,
    string SkillLevel);

public record ProfileLeaderboardRankDto(
    int? Rank,
    string SortBy,
    string Language,
    string Difficulty,
    string? Topic);
