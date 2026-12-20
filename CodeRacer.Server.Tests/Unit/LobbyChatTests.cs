using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models.Multiplayer;
using CodeRacer.Server.Services;
using CodeRacer.Server.Tests.TestDoubles;
using NSubstitute;

namespace CodeRacer.Server.Tests.Unit;

public class LobbyChatTests
{
    private readonly FixedTimeProvider _clock = new();
    private readonly IChatRateLimiter _rateLimiter = Substitute.For<IChatRateLimiter>();
    private readonly IChatCensor _censor = Substitute.For<IChatCensor>();
    private readonly LobbyManager _lobbyManager;
    private readonly LobbyChat _chat;
    private readonly LobbyRoom _room;

    public LobbyChatTests()
    {
        _lobbyManager = LobbyManagerFactory.Create(_clock);
        _rateLimiter.TryAcquire(Arg.Any<string>()).Returns(true);
        _censor.Censor(Arg.Any<string>()).Returns(call => call.Arg<string>());
        _chat = new LobbyChat(_lobbyManager, _rateLimiter, _censor, _clock);
        _room = _lobbyManager.CreateLobby("host-1", "Alice", null);
        _lobbyManager.JoinLobby(_room.Id, "guest-1", "Bob", null, out _);
    }

    [Fact]
    public void CreateMessage_FillsInTheSenderFromTheLobby()
    {
        var result = _chat.CreateMessage("guest-1", "  Ready?  ");

        Assert.Equal(SendChatMessageStatus.Sent, result.Status);
        Assert.NotNull(result.Message);
        Assert.NotEqual(Guid.Empty, result.Message.Id);
        Assert.Equal(_room.Id, result.Message.LobbyId);
        Assert.Equal("guest-1", result.Message.ConnectionId);
        Assert.Equal("Bob", result.Message.UserName);
        Assert.Equal("Ready?", result.Message.Text);
        Assert.Equal(_clock.GetUtcNow().UtcDateTime, result.Message.SentAt);
        Assert.Equal(DateTimeKind.Utc, result.Message.SentAt.Kind);
    }

    [Fact]
    public void CreateMessage_IsForThePlayersWhoAreInTheLobbyNow()
    {
        _lobbyManager.JoinLobby(_room.Id, "guest-2", "Cara", null, out _);
        _lobbyManager.LeaveLobby("guest-2");
        _lobbyManager.CreateLobby("stranger", "Eve", null);

        var result = _chat.CreateMessage("guest-1", "Ready?");

        Assert.Equal(["guest-1", "host-1"], result.RecipientConnectionIds?.Order());
    }

    [Fact]
    public void CreateMessage_KeepsTheOriginalTextNextToTheCensoredOne()
    {
        _censor.Censor("darn it").Returns("**** it");

        var message = _chat.CreateMessage("guest-1", " darn it ").Message;

        Assert.Equal("darn it", message?.Text);
        Assert.Equal("**** it", message?.CensoredText);
    }

    [Fact]
    public void CreateMessage_ConnectionWithoutALobby_IsRejected()
    {
        AssertRejected(SendChatMessageStatus.NotInLobby, _chat.CreateMessage("stranger", "Hi!"));
    }

    [Fact]
    public void CreateMessage_AfterLeavingTheLobby_IsRejected()
    {
        _lobbyManager.LeaveLobby("guest-1");

        AssertRejected(SendChatMessageStatus.NotInLobby, _chat.CreateMessage("guest-1", "Hi!"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \n\t ")]
    [InlineData("\u200B\u200B")]
    [InlineData("\u200B \u0301")]
    [InlineData("\u2800")]
    [InlineData("\u3164")]
    public void CreateMessage_WithoutText_IsRejected(string? text)
    {
        AssertRejected(SendChatMessageStatus.Empty, _chat.CreateMessage("host-1", text));
    }

    [Theory]
    [InlineData("one\ntwo", "one two")]
    [InlineData("one\u2028two\0", "one two")]
    [InlineData("👩\u200D💻", "👩\u200D💻")]
    public void CreateMessage_SendsOneLineAndKeepsEmojiWhole(string text, string expected)
    {
        Assert.Equal(expected, _chat.CreateMessage("host-1", text).Message?.Text);
    }

    [Fact]
    public void CreateMessage_LongestAllowedText_IsAccepted()
    {
        var text = new string('a', ILobbyChat.MaxMessageLength);

        Assert.Equal(text, _chat.CreateMessage("host-1", $" {text} ").Message?.Text);
    }

    [Fact]
    public void CreateMessage_TooLongText_IsRejected()
    {
        var text = new string('a', ILobbyChat.MaxMessageLength + 1);

        AssertRejected(SendChatMessageStatus.TooLong, _chat.CreateMessage("host-1", text));
    }

    [Fact]
    public void CreateMessage_OverTheMessageLimit_IsRejected()
    {
        _rateLimiter.TryAcquire("host-1").Returns(false);

        var result = _chat.CreateMessage("host-1", "Hi!");

        Assert.Equal(SendChatMessageStatus.TooManyMessages, result.Status);
        Assert.Null(result.Message);
    }

    [Fact]
    public void Forget_ClearsTheConnectionsMessageLimit()
    {
        _chat.Forget("host-1");

        _rateLimiter.Received(1).Remove("host-1");
    }

    // A message that is refused for its content or sender must not use up the sender's limit.
    private void AssertRejected(SendChatMessageStatus expected, SendChatMessageResult result)
    {
        Assert.Equal(expected, result.Status);
        Assert.Null(result.Message);
        _rateLimiter.DidNotReceiveWithAnyArgs().TryAcquire(default!);
    }
}
