using System.Net;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Settings;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Metrics;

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
        using var closedFactory = CreateFactoryWithMetricsOff();
        using var client = closedFactory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), "/metrics");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // Collecting values that nobody can read would only cost memory and CPU.
    [Fact]
    public void Metrics_NotEnabled_AreNotCollected()
    {
        using var closedFactory = CreateFactoryWithMetricsOff();

        Assert.Null(closedFactory.Services.GetService<MeterProvider>());
        Assert.NotNull(factory.Services.GetService<MeterProvider>());
    }

    [Fact]
    public void Metrics_AreOffByDefault()
    {
        Assert.False(new MetricsOptions().Enabled);
    }

    // UseSetting, not ConfigureAppConfiguration: Program.cs reads Metrics:Enabled before the app is built,
    // and values from ConfigureAppConfiguration only arrive after that.
    private WebApplicationFactory<Program> CreateFactoryWithMetricsOff() =>
        factory.WithWebHostBuilder(builder => builder.UseSetting("Metrics:Enabled", "false"));
}
