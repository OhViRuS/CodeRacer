using CodeRacer.Server.Models;

namespace CodeRacer.Server.Interfaces;

/// <summary>
/// Records CodeRacer's own live metrics (lobbies, races and saved results), exported at /metrics.
/// </summary>
public interface ICodeRacerMetrics
{
    /// <summary>A multiplayer lobby was opened.</summary>
    void LobbyOpened();

    /// <summary>A multiplayer lobby was closed, by its host or because its last player left.</summary>
    void LobbyClosed();

    /// <summary>A multiplayer race started with a snippet in the given language.</summary>
    void RaceStarted(ProgrammingLanguage language);

    /// <summary>Every remaining player in a multiplayer race finished.</summary>
    void RaceFinished();

    /// <summary>A race result was saved.</summary>
    void RaceResultSaved();
}
