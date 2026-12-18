namespace CodeRacer.Server.Models.Multiplayer;

/// <summary>How far a player has got in a race, as calculated by the server.</summary>
/// <param name="ProgressPercentage">0 to 100; below 100 until the whole snippet matches.</param>
/// <param name="Wpm">Words per minute, counting 5 correct characters as one word.</param>
/// <param name="IsCompleted">True only when the typed text matches the whole snippet.</param>
public sealed record RaceProgress(double ProgressPercentage, double Wpm, bool IsCompleted);
