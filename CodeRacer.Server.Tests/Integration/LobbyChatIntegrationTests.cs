using CodeRacer.Server.Dtos;
using CodeRacer.Server.Hubs;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;

namespace CodeRacer.Server.Tests.Integration;

/// <summary>Sends lobby chat messages between real SignalR clients.</summary>
[Collection(IntegrationTestCollection.Name)]
public class LobbyChatIntegrationTests(CodeRacerWebApplicationFactory factory)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task SendChatMessage_ReachesEveryPlayerOfTheLobby()
    {
        await using var host = await ChatClient.ConnectAsync(factory);
        await using var guest = await ChatClient.ConnectAsync(factory);
        var lobby = await host.CreateLobbyAsync("Alice");
        await guest.JoinLobbyAsync(lobby.Id, "Bob");

        await guest.SendAsync("you fucking legend");

        foreach (var player in new[] { host, guest })
        {
            var message = await player.NextMessageAsync();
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
        await using var host = await ChatClient.ConnectAsync(factory);
        await using var outsider = await ChatClient.ConnectAsync(factory);
        await host.CreateLobbyAsync("Alice");
        await outsider.CreateLobbyAsync("Eve");

        await host.SendAsync("Only for my lobby");
        await host.NextMessageAsync();

        await outsider.AssertNothingReceivedAsync();
    }

    // JoinLobby adds the connection to the SignalR group before it knows whether the player may join.
    [Fact]
    public async Task SendChatMessage_DoesNotReachAConnectionThatIsOnlyInTheSignalRGroup()
    {
        await using var host = await ChatClient.ConnectAsync(factory);
        await using var outsider = await ChatClient.ConnectAsync(factory);
        var lobby = await host.CreateLobbyAsync("Alice");
        await outsider.CreateLobbyAsync("Eve");
        await factory.Services.GetRequiredService<IHubContext<RaceHub>>()
            .Groups.AddToGroupAsync(outsider.ConnectionId, lobby.Id);

        await host.SendAsync("Only for players");
        await host.NextMessageAsync();

        await outsider.AssertNothingReceivedAsync();
    }

    /// <summary>One player's connection, which collects the chat messages it receives.</summary>
    private sealed class ChatClient : IAsyncDisposable
    {
        private readonly HubConnection _connection;
        private readonly System.Threading.Channels.Channel<ChatMessageDto> _messages =
            System.Threading.Channels.Channel.CreateUnbounded<ChatMessageDto>();

        private ChatClient(HubConnection connection)
        {
            _connection = connection;
            _connection.On<ChatMessageDto>(
                RaceHubEvents.ChatMessageReceived,
                message => _messages.Writer.TryWrite(message));
        }

        public string ConnectionId => _connection.ConnectionId!;

        public static async Task<ChatClient> ConnectAsync(CodeRacerWebApplicationFactory factory)
        {
            var client = new ChatClient(new HubConnectionBuilder()
                .WithUrl(new Uri(factory.Server.BaseAddress, "/hubs/race"), options =>
                {
                    // The test server is in memory, so there is no real port to open a WebSocket to.
                    options.Transports = HttpTransportType.LongPolling;
                    options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                })
                .Build());
            await client._connection.StartAsync();
            return client;
        }

        public Task<LobbyRoomDto> CreateLobbyAsync(string userName) =>
            _connection.InvokeAsync<LobbyRoomDto>("CreateLobby", userName);

        public Task<LobbyRoomDto> JoinLobbyAsync(string lobbyId, string userName) =>
            _connection.InvokeAsync<LobbyRoomDto>("JoinLobby", lobbyId, userName);

        public Task SendAsync(string text) => _connection.InvokeAsync("SendChatMessage", text);

        public Task<ChatMessageDto> NextMessageAsync() =>
            _messages.Reader.ReadAsync().AsTask().WaitAsync(Timeout);

        /// <summary>
        /// Messages to one connection arrive in order, so once its own message is back, an earlier one
        /// meant for another lobby would have been here first. The client must be in a lobby.
        /// </summary>
        public async Task AssertNothingReceivedAsync()
        {
            await SendAsync("marker");
            Assert.Equal("marker", (await NextMessageAsync()).Text);
        }

        public ValueTask DisposeAsync() => _connection.DisposeAsync();
    }
}
