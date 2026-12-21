namespace CodeRacer.Server.Exceptions;

/// <summary>A guest asked for a name they cannot use. The message tells the player why.</summary>
public class PlayerNameRejectedException(string message) : Exception(message);
