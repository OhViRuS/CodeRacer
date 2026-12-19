using CodeRacer.Server.Models.Multiplayer;

namespace CodeRacer.Server.Interfaces;

/// <summary>Rules of the lobby chat: who may write, what a message may contain and how often.</summary>
public interface ILobbyChat
{
    /// <summary>Longest message in characters, counted after trimming.</summary>
    const int MaxMessageLength = 200;

    /// <summary>
    /// Checks a message from the given connection and completes it with the sender's lobby and name.
    /// Messages are not stored; the caller passes an accepted one on to the lobby.
    /// </summary>
    SendChatMessageResult CreateMessage(string connectionId, string? text);

    /// <summary>Drops what is remembered about a connection that has closed.</summary>
    void Forget(string connectionId);
}
