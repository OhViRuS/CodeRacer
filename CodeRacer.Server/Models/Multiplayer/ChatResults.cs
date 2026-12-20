using CodeRacer.Server.Dtos;

namespace CodeRacer.Server.Models.Multiplayer;

public enum SendChatMessageStatus
{
    Sent,
    NotInLobby,
    Empty,
    TooLong,
    TooManyMessages
}

/// <summary>
/// Outcome of a chat message. <see cref="Message"/> and the connections of the players who should
/// receive it are set only when the status is <see cref="SendChatMessageStatus.Sent"/>.
/// </summary>
public sealed record SendChatMessageResult(
    SendChatMessageStatus Status,
    ChatMessageDto? Message = null,
    IReadOnlyList<string>? RecipientConnectionIds = null);
