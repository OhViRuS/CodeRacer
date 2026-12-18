using CodeRacer.Server.Models;

namespace CodeRacer.Server.Interfaces;

/// <summary>Read access to one user's own race results.</summary>
public interface IRaceHistoryQueries
{
    /// <summary>Gets all race results for a specific user, ordered by most recent first.</summary>
    Task<IReadOnlyList<RaceResult>> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Gets race results for a specific user within a date range.</summary>
    Task<IReadOnlyList<RaceResult>> GetByUserIdAndDateRangeAsync(
        Guid userId,
        DateTime from,
        DateTime to,
        CancellationToken cancellationToken);

    /// <summary>Gets the most recent N race results for a user.</summary>
    Task<IReadOnlyList<RaceResult>> GetRecentByUserIdAsync(
        Guid userId,
        int count,
        CancellationToken cancellationToken);
}
