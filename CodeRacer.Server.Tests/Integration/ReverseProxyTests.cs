using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace CodeRacer.Server.Tests.Integration;

/// <summary>Per-IP rate limits when the app runs behind a host's reverse proxy.</summary>
[Collection(IntegrationTestCollection.Name)]
public class ReverseProxyTests(CodeRacerWebApplicationFactory factory)
{
    private const string ClientIpHeader = "CF-Connecting-IP";

    [Fact]
    public async Task RateLimit_BehindAProxy_CountsEachVisitorSeparately()
    {
        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.TooManyRequests, HttpStatusCode.OK],
            await SearchFromAsync(proxyEnabled: true, "203.0.113.1", "203.0.113.1", "203.0.113.2"));
    }

    [Fact]
    public async Task RateLimit_BehindAProxy_IgnoresAnAddressInAnotherHeader()
    {
        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.TooManyRequests],
            await SearchFromAsync(proxyEnabled: true, ["203.0.113.1", "203.0.113.1"], fakeHeader: "X-Forwarded-For"));
    }

    // Without a proxy the header comes from the visitor, who could get around the limit with it.
    [Fact]
    public async Task RateLimit_WithoutAProxy_IgnoresTheHeader()
    {
        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.TooManyRequests],
            await SearchFromAsync(proxyEnabled: false, "203.0.113.1", "203.0.113.2"));
    }

    // The proxy already sends visitors to HTTPS. Its own requests, such as health checks, use plain HTTP.
    [Theory]
    [InlineData(true, HttpStatusCode.OK)]
    [InlineData(false, HttpStatusCode.TemporaryRedirect)]
    public async Task HttpRequest_IsOnlyRedirectedToHttpsWithoutAProxy(bool proxyEnabled, HttpStatusCode expected)
    {
        using var httpsFactory = factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ReverseProxy:Enabled"] = proxyEnabled.ToString(),
                    ["https_port"] = "443"
                })));
        using var client = httpsFactory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        using var response = await client.GetAsync("/health/live");

        Assert.Equal(expected, response.StatusCode);
    }

    private Task<List<HttpStatusCode>> SearchFromAsync(bool proxyEnabled, params string[] addresses) =>
        SearchFromAsync(proxyEnabled, addresses, fakeHeader: null);

    // Sends one search per address to an app that allows a single search per visitor. The fake header,
    // if any, gets a different address in every request.
    private async Task<List<HttpStatusCode>> SearchFromAsync(bool proxyEnabled, string[] addresses, string? fakeHeader)
    {
        using var limitedFactory = factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, config) =>
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ReverseProxy:Enabled"] = proxyEnabled.ToString(),
                    ["ReverseProxy:ClientIpHeader"] = ClientIpHeader,
                    ["RateLimiting:UserSearch:PermitLimit"] = "1",
                    ["RateLimiting:UserSearch:WindowSeconds"] = "60"
                })));
        using var client = limitedFactory.CreateClient();

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < addresses.Length; i++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/users/search?query=a");
            request.Headers.Add(ClientIpHeader, addresses[i]);
            if (fakeHeader is not null)
            {
                request.Headers.Add(fakeHeader, $"198.51.100.{i + 1}");
            }

            using var response = await client.SendAsync(request);
            statuses.Add(response.StatusCode);
        }

        return statuses;
    }
}
