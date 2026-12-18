using CodeRacer.Server.Models;

namespace CodeRacer.Server.Interfaces;

/// <summary>
/// Saving, reading and deleting a user's race results: the generic CRUD operations plus the
/// user's own history. Used by the race result service.
/// <para>
/// Statistics and leaderboards are separate, smaller interfaces (<see cref="IRaceStatisticsQueries"/>,
/// <see cref="ILeaderboardQueries"/>), so a class that only reads the leaderboard does not depend on
/// methods that save or delete results (Interface Segregation Principle). One repository class
/// implements all of them.
/// </para>
/// </summary>
public interface IRaceResultRepository : IRepository<RaceResult>, IRaceHistoryQueries
{
}
