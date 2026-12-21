using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Repositories;
using CodeRacer.Server.Services;
using CodeRacer.Server.Services.Profile;
using CodeRacer.Server.Strategies;

namespace CodeRacer.Server.Startup;

/// <summary>Saved race results and what is built from them: leaderboards, profiles and recommendations.</summary>
public static class StatisticsSetup
{
    public static IServiceCollection AddCodeRacerStatistics(this IServiceCollection services)
    {
        // One repository per request behind four small interfaces, so each service asks only for the
        // queries it uses (Interface Segregation) and all of them share the request's DbContext.
        services.AddScoped<RaceResultRepository>();
        services.AddScoped<IRaceResultRepository>(sp => sp.GetRequiredService<RaceResultRepository>());
        services.AddScoped<IRaceHistoryQueries>(sp => sp.GetRequiredService<RaceResultRepository>());
        services.AddScoped<IRaceStatisticsQueries>(sp => sp.GetRequiredService<RaceResultRepository>());
        services.AddScoped<ILeaderboardQueries>(sp => sp.GetRequiredService<RaceResultRepository>());

        // Decorated: the wrapper counts saved results, the real service stays unchanged.
        services.AddScoped<RaceResultService>();
        services.AddScoped<IRaceResultService>(sp => new RaceResultServiceMetricsDecorator(
            sp.GetRequiredService<RaceResultService>(),
            sp.GetRequiredService<ICodeRacerMetrics>()));

        // Leaderboards: one strategy per way of sorting, so a new sort is a new class.
        services.AddScoped<ILeaderboardSortStrategy, TypingSpeedLeaderboardSortStrategy>();
        services.AddScoped<ILeaderboardSortStrategy, AccuracyLeaderboardSortStrategy>();
        services.AddScoped<ILeaderboardSortStrategy, CompletionTimeLeaderboardSortStrategy>();
        services.AddScoped<ILeaderboardService, LeaderboardService>();
        services.AddSingleton<ILeaderboardCache, LeaderboardCache>(); // shared by all requests

        // Profile: the service loads the data; the skill level rules, history sections and best
        // leaderboard placement are separate parts.
        services.AddSingleton<ISkillLevelClassifier, SkillLevelClassifier>();
        services.AddSingleton<IRaceHistorySummarizer, RaceHistorySummarizer>();
        services.AddScoped<IBestLeaderboardRankFinder, BestLeaderboardRankFinder>(); // uses the scoped repository
        services.AddScoped<IUserStatisticsService, UserStatisticsService>();

        // Recommendations: one rule per kind of advice, so a new kind is a new class.
        services.AddSingleton<IRecommendationRule, StarterRecommendationRule>();
        services.AddSingleton<IRecommendationRule, AccuracyPracticeRecommendationRule>();
        services.AddSingleton<IRecommendationRule, LevelUpRecommendationRule>();
        services.AddSingleton<IRecommendationRule, ExploreNewRecommendationRule>();
        services.AddSingleton<IRecommendationRule, SpeedPracticeRecommendationRule>();
        services.AddScoped<IRecommendationService, RecommendationService>();
        return services;
    }
}
