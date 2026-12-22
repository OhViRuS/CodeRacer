using System.Net;
using System.Text.Json;
using CodeRacer.Server.Models;
using CodeRacer.Server.Services.Email;
using CodeRacer.Server.Settings;
using CodeRacer.Server.Tests.TestDoubles;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace CodeRacer.Server.Tests.Unit;

public class BrevoEmailSenderTests
{
    private const string ApiKey = "test-api-key";

    private static readonly EmailMessage Message =
        new("racer@example.com", "Reset your CodeRacer password", "Open https://coderacer.example/?reset=TOKEN");

    private static BrevoEmailSender CreateSender(RecordingHttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(BrevoEmailSender.HttpClientName).Returns(_ => new HttpClient(handler));
        return new BrevoEmailSender(factory, Options.Create(new EmailOptions
        {
            ApiKey = ApiKey,
            FromAddress = "noreply@example.com",
            FromName = "CodeRacer"
        }));
    }

    [Fact]
    public async Task SendAsync_PostsThePlainTextEmailToBrevosApiWithTheKey()
    {
        var handler = new RecordingHttpMessageHandler();

        await CreateSender(handler).SendAsync(Message, CancellationToken.None);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.Equal(BrevoEmailSender.SendEmailUrl, request.Uri?.ToString());
        Assert.Equal(ApiKey, request.Headers["api-key"]);
        using var json = JsonDocument.Parse(request.Body);
        var root = json.RootElement;
        Assert.Equal("noreply@example.com", root.GetProperty("sender").GetProperty("email").GetString());
        Assert.Equal("CodeRacer", root.GetProperty("sender").GetProperty("name").GetString());
        Assert.Equal("racer@example.com", root.GetProperty("to")[0].GetProperty("email").GetString());
        Assert.Equal(Message.Subject, root.GetProperty("subject").GetString());
        Assert.Equal(Message.Body, root.GetProperty("textContent").GetString());
    }

    // The email worker treats an exception as a failed email and frees the reset link again.
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task SendAsync_BrevoRefuses_ThrowsWithoutTheKeyInTheMessage(HttpStatusCode status)
    {
        var sender = CreateSender(new RecordingHttpMessageHandler(status));

        var exception = await Assert.ThrowsAsync<HttpRequestException>(
            () => sender.SendAsync(Message, CancellationToken.None));

        Assert.Equal(status, exception.StatusCode);
        Assert.DoesNotContain(ApiKey, exception.Message, StringComparison.Ordinal);
    }
}
