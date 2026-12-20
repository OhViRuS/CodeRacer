namespace CodeRacer.Server.Dtos;

/// <summary>
/// A lobby chat message as sent to the players. The server fills in the sender. Both versions of
/// the text are sent, so each player can choose whether to see the censored one
/// (<see cref="CensoredText"/>); it equals <see cref="Text"/> when there was nothing to hide.
/// </summary>
public record ChatMessageDto(
    Guid Id,
    string LobbyId,
    string ConnectionId,
    string UserName,
    string Text,
    string CensoredText,
    DateTime SentAt);
