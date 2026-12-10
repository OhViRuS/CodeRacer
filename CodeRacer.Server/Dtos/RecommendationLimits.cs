namespace CodeRacer.Server.Dtos;

/// <summary>
/// Shared query limits for personalized challenge recommendations so controllers
/// and services depend on a shared contract rather than a concrete service implementation.
/// </summary>
public static class RecommendationLimits
{
    public const int DefaultLimit = 3;
    public const int MaxLimit = 10;
}
