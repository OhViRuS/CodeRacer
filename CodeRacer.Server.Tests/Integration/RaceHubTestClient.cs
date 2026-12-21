using System.Collections.Concurrent;
using System.Threading.Channels;
using CodeRacer.Server.Dtos;
using CodeRacer.Server.Hubs;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;

namespace CodeRacer.Server.Tests.Integration;

/// <summary>
/// One player's real SignalR connection to the race hub of the test server. Every event the hub
/// sends is collected, so a test can wait for it or check that it never arrived.
/// </summary>
public sealed class RaceHubTestClient : IAsyncDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly HubConnection _connection;
    private readonly ConcurrentDictionary<string, Channel<object>> _events = new();

    private RaceHubTestClient(HubConnection connection)
    {
        _connection = connection;
        Collect<LobbyRoomDto>(RaceHubEvents.LobbyUpdated);
        Collect<PlayerLeftDto>(RaceHubEvents.PlayerLeft);
        Collect<string>(RaceHubEvents.LobbyClosed);
        Collect<GameStartedDto>(RaceHubEvents.GameStarted);
        Collect<PlayerProgressDto>(RaceHubEvents.PlayerProgressUpdated);
        Collect<LobbyRoomDto>(RaceHubEvents.GameFinished);
        Collect<ChatMessageDto>(RaceHubEvents.ChatMessageReceived);
    }

    public string ConnectionId => _connection.ConnectionId!;

    /// <summary>Connects as a guest, or as the signed-in user whose token is given.</summary>
    public static async Task<RaceHubTestClient> ConnectAsync(CodeRacerWebApplicationFactory factory, string? token = null)
    {
        var client = new RaceHubTestClient(new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, "/hubs/race"), options =>
            {
                // The test server runs in memory, so there is no real port to open a WebSocket to.
                options.Transports = HttpTransportType.LongPolling;
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                if (token is not null)
                {
                    options.AccessTokenProvider = () => Task.FromResult<string?>(token);
                }
            })
            .Build());
        await client._connection.StartAsync();
        return client;
    }

    public Task<LobbyRoomDto> CreateLobbyAsync(string? userName) =>
        _connection.InvokeAsync<LobbyRoomDto>("CreateLobby", userName);

    public Task<LobbyRoomDto> JoinLobbyAsync(string? lobbyId, string? userName) =>
        _connection.InvokeAsync<LobbyRoomDto>("JoinLobby", lobbyId, userName);

    public Task StartGameAsync(string lobbyId, Guid snippetId) =>
        _connection.InvokeAsync("StartGame", lobbyId, snippetId);

    public Task UpdateProgressAsync(string? typedText) =>
        _connection.InvokeAsync("UpdateProgress", typedText);

    public Task SendChatMessageAsync(string? text) =>
        _connection.InvokeAsync("SendChatMessage", text);

    public Task LeaveLobbyAsync() => _connection.InvokeAsync("LeaveLobby");

    public Task CloseLobbyAsync(string lobbyId) => _connection.InvokeAsync("CloseLobby", lobbyId);

    /// <summary>Ends the connection the way a closed browser tab does.</summary>
    public Task DisconnectAsync() => _connection.StopAsync();

    /// <summary>Waits for the next event of the given name.</summary>
    public async Task<T> NextAsync<T>(string eventName) =>
        (T)await _events[eventName].Reader.ReadAsync().AsTask().WaitAsync(Timeout);

    /// <summary>
    /// Checks that no event of the given name arrived. The hub sends one connection's messages in
    /// order, so once a call of this connection has returned, an earlier event would already be here.
    /// </summary>
    public async Task AssertNoEventAsync(string eventName)
    {
        // A null text is ignored by the hub, so this call only waits for everything sent before it.
        await UpdateProgressAsync(null);
        Assert.False(_events[eventName].Reader.TryRead(out _), $"Unexpected {eventName} event.");
    }

    /// <summary>Throws unless the hub call fails with the given message for the player.</summary>
    public static async Task AssertRejectedAsync(Func<Task> call, string message)
    {
        var exception = await Assert.ThrowsAsync<HubException>(call);
        Assert.EndsWith(message, exception.Message, StringComparison.Ordinal);
    }

    public ValueTask DisposeAsync() => _connection.DisposeAsync();

    private void Collect<T>(string eventName)
    {
        var channel = _events.GetOrAdd(eventName, _ => Channel.CreateUnbounded<object>());
        _connection.On<T>(eventName, payload => channel.Writer.TryWrite(payload!));
    }
}
