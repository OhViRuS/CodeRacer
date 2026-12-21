using System.Net;
using System.Net.Http.Json;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Services.Email;
using CodeRacer.Server.Tests.TestDoubles;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CodeRacer.Server.Tests.Integration;

/// <summary>
/// Sending reset emails through Brevo's web API (Render's free plan blocks the mail ports), and the
/// endpoint that tells the website whether to offer "Forgot password?" at all.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class EmailDeliveryIntegrationTests(CodeRacerWebApplicationFactory factory)
{
    private const string ApiKey = "integration-test-key";

    [Fact]
    public async Task ResetAvailability_NoWayToSendEmail_IsFalse()
    {
        var response = await factory.CreateClient().GetFromJsonAsync<AvailabilityResponse>("/api/users/forgot-password/available");

        Assert.False(response!.Available);
    }

    [Fact]
    public async Task ResetAvailability_WithABrevoApiKey_IsTrueAndUsesTheBrevoSender()
    {
        using var brevoFactory = WithBrevo(new RecordingHttpMessageHandler());

        var response = await brevoFactory.CreateClient().GetFromJsonAsync<AvailabilityResponse>("/api/users/forgot-password/available");

        Assert.True(response!.Available);
        Assert.IsType<BrevoEmailSender>(brevoFactory.Services.GetRequiredService<IEmailSender>());
    }

    [Fact]
    public async Task ForgotPassword_WithABrevoApiKey_SendsTheResetLinkThroughBrevo()
    {
        var brevo = new RecordingHttpMessageHandler();
        using var brevoFactory = WithBrevo(brevo);
        var client = brevoFactory.CreateClient();
        var account = await IntegrationTestData.RegisterAsync(client, "brevo");

        var response = await client.PostAsJsonAsync("/api/users/forgot-password", new { email = account.User.Email });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var request = await WaitForRequestAsync(brevo);
        Assert.Equal(BrevoEmailSender.SendEmailUrl, request.Uri?.ToString());
        Assert.Equal(ApiKey, request.Headers["api-key"]);
        Assert.Contains(account.User.Email, request.Body, StringComparison.Ordinal);
        Assert.Contains("?reset=", request.Body, StringComparison.Ordinal);
    }

    private WebApplicationFactory<Program> WithBrevo(RecordingHttpMessageHandler brevo) =>
        factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Email:ApiKey"] = ApiKey,
                ["Email:FromAddress"] = "noreply@example.com"
            }));
            builder.ConfigureTestServices(services =>
                services.AddHttpClient(BrevoEmailSender.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => brevo));
        });

    // Emails are sent by a background worker, so the request arrives shortly after the response.
    private static async Task<RecordedRequest> WaitForRequestAsync(RecordingHttpMessageHandler brevo)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            if (brevo.Requests.TryPeek(out var request))
            {
                return request;
            }

            await Task.Delay(50);
        }

        throw new TimeoutException("No email reached the Brevo API.");
    }

    private sealed record AvailabilityResponse(bool Available);
}
