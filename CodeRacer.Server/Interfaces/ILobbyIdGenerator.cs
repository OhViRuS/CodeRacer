namespace CodeRacer.Server.Interfaces;

/// <summary>Creates the short codes players type or share to join a lobby.</summary>
public interface ILobbyIdGenerator
{
    /// <summary>Returns a new code. It may repeat; the caller makes sure codes stay unique.</summary>
    string Generate();
}
