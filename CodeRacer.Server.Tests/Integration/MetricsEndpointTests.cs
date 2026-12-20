using System.Net;
using CodeRacer.Server.Interfaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CodeRacer.Server.Tests.Integration;

/// <summary>/metrics exports CodeRacer's own metrics and the built-in ASP.NET Core ones in Prometheus format.</summary>
[Collection(IntegrationTestCollection.Name)]
public class MetricsEndpointTests(CodeRacerWebApplicationFactory factory)
{
    [Fact]
    public async Task Metrics_ExportsCodeRacerAndBuiltInMetrics()
    {
        var client = factory.CreateClient();
        var lobbyManager = factory.Services.GetRequiredService<ILobbyManager>();
        var connectionId = $"metrics-{Guid.NewGuid():N}";

        // A metric only appears once it has a value: open a lobby and send one HTTP request first.
        lobbyManager.CreateLobby(connectionId, "Alice", null);
        try
        {
            await client.GetAsync("/health/live");

            var response = await client.GetAsync("/metrics");
            var body = await response.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("coderacer_lobbies_active", body, StringComparison.Ordinal);
            Assert.Contains("http_server_request_duration", body, StringComparison.Ordinal);
        }
        finally
        {
            // The lobby manager is shared by every integration test: close the lobby again.
            lobbyManager.LeaveLobby(connectionId);
        }
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("HEAD")]
    [InlineData("POST")]
    public async Task Metrics_NotEnabled_ReturnsNotFound(string method)
    {
        // Null removes the value from appsettings.Testing.json, so this also checks that metrics are off by default.
        using var closedFactory = factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?> { ["Metrics:Enabled"] = null })));
        using var client = closedFactory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), "/metrics");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
