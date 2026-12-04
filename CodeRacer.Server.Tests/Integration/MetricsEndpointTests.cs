using System.Net;
using CodeRacer.Server.Interfaces;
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
        // A metric only appears once it has a value: open a lobby and send one HTTP request first.
        factory.Services.GetRequiredService<ILobbyManager>().CreateLobby($"metrics-{Guid.NewGuid():N}", "Alice");
        await client.GetAsync("/health/live");

        var response = await client.GetAsync("/metrics");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("coderacer_lobbies_active", body, StringComparison.Ordinal);
        Assert.Contains("http_server_request_duration", body, StringComparison.Ordinal);
    }
}
