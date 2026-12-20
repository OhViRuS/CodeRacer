using CodeRacer.Server.Dtos;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models.Multiplayer;

namespace CodeRacer.Server.Services;

/// <summary>
/// Lobby chat rules. The sender's name always comes from the lobby, never from the client, so
/// nobody can write in another player's name.
/// </summary>
public sealed class LobbyChat(
    ILobbyManager lobbyManager,
    IChatRateLimiter rateLimiter,
    IChatCensor censor,
    TimeProvider timeProvider) : ILobbyChat
{
    private readonly ILobbyManager _lobbyManager = lobbyManager;
    private readonly IChatRateLimiter _rateLimiter = rateLimiter;
    private readonly IChatCensor _censor = censor;
    private readonly TimeProvider _timeProvider = timeProvider;

    public SendChatMessageResult CreateMessage(string connectionId, string? text)
    {
        var room = _lobbyManager.GetLobbyByConnectionId(connectionId);
        if (room is null || !room.TryToDto(out var lobby))
        {
            return new SendChatMessageResult(SendChatMessageStatus.NotInLobby);
        }

        var sender = lobby.Players.FirstOrDefault(player => player.ConnectionId == connectionId);
        if (sender is null)
        {
            return new SendChatMessageResult(SendChatMessageStatus.NotInLobby);
        }

        var message = ChatMessageText.Clean(text);
        if (message.Length == 0)
        {
            return new SendChatMessageResult(SendChatMessageStatus.Empty);
        }

        if (message.Length > ILobbyChat.MaxMessageLength)
        {
            return new SendChatMessageResult(SendChatMessageStatus.TooLong);
        }

        // Last, so that only messages that would be sent count towards the limit.
        if (!_rateLimiter.TryAcquire(connectionId))
        {
            return new SendChatMessageResult(SendChatMessageStatus.TooManyMessages);
        }

        return new SendChatMessageResult(
            SendChatMessageStatus.Sent,
            new ChatMessageDto(
                Guid.NewGuid(),
                lobby.Id,
                connectionId,
                sender.UserName,
                message,
                _censor.Censor(message),
                _timeProvider.GetUtcNow().UtcDateTime),
            lobby.Players.Select(player => player.ConnectionId).ToList());
    }

    public void Forget(string connectionId) => _rateLimiter.Remove(connectionId);
}
