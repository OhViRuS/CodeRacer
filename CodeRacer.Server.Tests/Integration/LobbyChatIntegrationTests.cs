using CodeRacer.Server.Dtos;
using CodeRacer.Server.Hubs;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Services;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;

namespace CodeRacer.Server.Tests.Integration;

/// <summary>Sends lobby chat messages between real SignalR clients.</summary>
[Collection(IntegrationTestCollection.Name)]
public class LobbyChatIntegrationTests(CodeRacerWebApplicationFactory factory)
{
    private Task<RaceHubTestClient> ConnectAsync() => RaceHubTestClient.ConnectAsync(factory);

    [Fact]
    public async Task SendChatMessage_ReachesEveryPlayerOfTheLobby()
    {
        await using var host = await ConnectAsync();
        await using var guest = await ConnectAsync();
        var lobby = await host.CreateLobbyAsync("Alice");
        await guest.JoinLobbyAsync(lobby.Id, "Bob");

        await guest.SendChatMessageAsync("you fucking legend");

        foreach (var player in new[] { host, guest })
        {
            var message = await player.NextAsync<ChatMessageDto>(RaceHubEvents.ChatMessageReceived);
            Assert.Equal(lobby.Id, message.LobbyId);
            Assert.Equal(guest.ConnectionId, message.ConnectionId);
            Assert.Equal("Bob", message.UserName);
            Assert.Equal("you fucking legend", message.Text);
            Assert.Equal("you ******* legend", message.CensoredText);
        }
    }

    [Fact]
    public async Task SendChatMessage_DoesNotReachAPlayerOfAnotherLobby()
    {
        await using var host = await ConnectAsync();
        await using var outsider = await ConnectAsync();
        await host.CreateLobbyAsync("Alice");
        await outsider.CreateLobbyAsync("Eve");

        await host.SendChatMessageAsync("Only for my lobby");
        await host.NextAsync<ChatMessageDto>(RaceHubEvents.ChatMessageReceived);

        await outsider.AssertNoEventAsync(RaceHubEvents.ChatMessageReceived);
    }

    // JoinLobby adds the connection to the SignalR group before it knows whether the player may join.
    [Fact]
    public async Task SendChatMessage_DoesNotReachAConnectionThatIsOnlyInTheSignalRGroup()
    {
        await using var host = await ConnectAsync();
        await using var outsider = await ConnectAsync();
        var lobby = await host.CreateLobbyAsync("Alice");
        await outsider.CreateLobbyAsync("Eve");
        await factory.Services.GetRequiredService<IHubContext<RaceHub>>()
            .Groups.AddToGroupAsync(outsider.ConnectionId, lobby.Id);

        await host.SendChatMessageAsync("Only for players");
        await host.NextAsync<ChatMessageDto>(RaceHubEvents.ChatMessageReceived);

        await outsider.AssertNoEventAsync(RaceHubEvents.ChatMessageReceived);
    }

    [Fact]
    public async Task SendChatMessage_OutsideALobby_IsRejected()
    {
        await using var player = await ConnectAsync();

        await RaceHubTestClient.AssertRejectedAsync(
            () => player.SendChatMessageAsync("Hello?"),
            "You are not in a lobby.");
    }

    [Fact]
    public async Task SendChatMessage_LongerThanTheLimit_IsRejectedAndNotSent()
    {
        await using var host = await ConnectAsync();
        await host.CreateLobbyAsync("Alice");

        await RaceHubTestClient.AssertRejectedAsync(
            () => host.SendChatMessageAsync(new string('a', ILobbyChat.MaxMessageLength + 1)),
            $"The message must be at most {ILobbyChat.MaxMessageLength} characters.");
        await host.AssertNoEventAsync(RaceHubEvents.ChatMessageReceived);
    }

    [Fact]
    public async Task SendChatMessage_TooManyInAShortTime_RejectsTheExtraMessage()
    {
        await using var host = await ConnectAsync();
        await host.CreateLobbyAsync("Alice");
        for (var i = 0; i < SlidingWindowChatRateLimiter.MaxMessages; i++)
        {
            await host.SendChatMessageAsync($"message {i}");
        }

        await RaceHubTestClient.AssertRejectedAsync(
            () => host.SendChatMessageAsync("one too many"),
            "You are sending messages too fast. Wait a few seconds.");
    }
}
