using CodeRacer.Server.Models;

namespace CodeRacer.Server.Interfaces;

/// <summary>Read access to the figures and history shown on a user's statistics and profile.</summary>
public interface IRaceStatisticsQueries
{
    /// <summary>
    /// Calculates a user's race statistics in the database without loading their results.
    /// Returns null when the user has no races.
    /// </summary>
    Task<RaceStatistics?> GetStatisticsByUserIdAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Gets a user's results with their snippets for profile breakdowns, newest first.</summary>
    Task<IReadOnlyList<RaceResult>> GetProfileResultsByUserIdAsync(Guid userId, CancellationToken cancellationToken);
}
