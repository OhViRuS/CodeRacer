using CodeRacer.Server.Models.Multiplayer;

namespace CodeRacer.Server.Interfaces;

/// <summary>
/// Scores a player's typed text against the race snippet. Kept apart from the lobby state in
/// <see cref="ILobbyManager"/>, so the scoring rules can be tested and changed on their own.
/// </summary>
public interface IRaceProgressCalculator
{
    RaceProgress Calculate(string snippetText, string typedText, TimeSpan elapsed);
}
