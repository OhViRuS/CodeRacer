using System.Net;
using System.Net.Http.Json;
using CodeRacer.Server.Data;
using CodeRacer.Server.Dtos;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using CodeRacer.Server.Tests.TestDoubles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CodeRacer.Server.Tests.Integration;

/// <summary>
/// Integration tests for the forgotten password flow through the real pipeline: request a link,
/// read it from the queued email, set a new password, and try the old and used tokens.
/// Emails go to a recording queue instead of being sent.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class PasswordResetIntegrationTests
{
    private const string OldPassword = "OldPassword123!";
    private const string NewPassword = "BrandNewPassword456!";

    private readonly CodeRacerWebApplicationFactory _factory;
    private readonly RecordingEmailQueue _emails = new();
    private readonly HttpClient _client;

    public PasswordResetIntegrationTests(CodeRacerWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory
            .WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            {
                services.RemoveAll<IEmailQueue>();
                services.AddSingleton<IEmailQueue>(_emails);
            }))
            .CreateClient();
    }

    private async Task<RegisterUserRequest> RegisterUserAsync()
    {
        var suffix = Guid.NewGuid().ToString()[..8];
        var request = new RegisterUserRequest("reset" + suffix, "reset" + suffix + "@example.com", OldPassword, OldPassword);
        var response = await _client.PostAsJsonAsync("/api/users/register", request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return request;
    }

    private Task<HttpResponseMessage> LoginAsync(string userNameOrEmail, string password) =>
        _client.PostAsJsonAsync("/api/users/login", new LoginRequest(userNameOrEmail, password));

    private Task<HttpResponseMessage> ForgotPasswordAsync(string email) =>
        _client.PostAsJsonAsync("/api/users/forgot-password", new ForgotPasswordRequest(email));

    private Task<HttpResponseMessage> ResetPasswordAsync(string token, string password, string? confirmation = null) =>
        _client.PostAsJsonAsync(
            "/api/users/reset-password",
            new ResetPasswordRequest(token, password, confirmation ?? password));

    private async Task<string> RequestTokenAsync(string email)
    {
        var response = await ForgotPasswordAsync(email);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return _emails.LatestResetTokenFor(email);
    }

    [Fact]
    public async Task ForgotPassword_ThenReset_ChangesThePassword()
    {
        // Arrange
        var user = await RegisterUserAsync();
        var token = await RequestTokenAsync(user.Email);

        // Act
        var response = await ResetPasswordAsync(token, NewPassword);

        // Assert - the new password works, the old one does not
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(user.UserName, NewPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(user.UserName, OldPassword)).StatusCode);
    }

    [Fact]
    public async Task ForgotPassword_EmailInDifferentCase_StillSendsTheLink()
    {
        // Arrange
        var user = await RegisterUserAsync();

        // Act
        var response = await ForgotPasswordAsync(user.Email.ToUpperInvariant());

        // Assert - the email goes to the address stored on the account
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Contains(_emails.Messages, message => message.To == user.Email && message.Body.Contains("?reset="));
    }

    [Fact]
    public async Task ForgotPassword_UnknownAndKnownEmail_GetTheSameResponse()
    {
        // Arrange
        var user = await RegisterUserAsync();

        // Act
        var known = await ForgotPasswordAsync(user.Email);
        var unknown = await ForgotPasswordAsync("nobody" + Guid.NewGuid().ToString()[..8] + "@example.com");

        // Assert - same status and body, and no email for the unknown address
        Assert.Equal(known.StatusCode, unknown.StatusCode);
        Assert.Equal(await known.Content.ReadAsStringAsync(), await unknown.Content.ReadAsStringAsync());
        Assert.DoesNotContain(_emails.Messages, message => message.To.StartsWith("nobody", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ForgotPassword_GuestAccountEmail_SendsNothing()
    {
        // Act
        var response = await ForgotPasswordAsync(GuestAccount.Email);

        // Assert
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Empty(_emails.Messages);
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("")]
    public async Task ForgotPassword_TextThatIsNotAnEmail_Returns400(string email)
    {
        // Act
        var response = await ForgotPasswordAsync(email);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ForgotPassword_RequestedManyTimes_SendsOnlyUpToTheLimitOfActiveLinks()
    {
        // Arrange
        var user = await RegisterUserAsync();

        // Act
        for (var i = 0; i < 6; i++)
        {
            Assert.Equal(HttpStatusCode.Accepted, (await ForgotPasswordAsync(user.Email)).StatusCode);
        }

        // Assert - the default limit is three active links, and the answer never changed
        Assert.Equal(3, _emails.Messages.Count(message => message.To == user.Email));
    }

    [Fact]
    public async Task ForgotPassword_RequestedAtTheSameTime_NeverExceedsTheLimitOfActiveLinks()
    {
        // The lock that makes the limit atomic needs a real database; the in-memory fallback
        // (a machine without Docker) has none. CI always has PostgreSQL.
        using (var scope = _factory.Services.CreateScope())
        {
            if (!scope.ServiceProvider.GetRequiredService<CodeRacerDbContext>().Database.IsRelational())
            {
                return;
            }
        }

        // Arrange
        var user = await RegisterUserAsync();

        // Act - ten requests at once for the same account
        var responses = await Task.WhenAll(
            Enumerable.Range(0, 10).Select(_ => ForgotPasswordAsync(user.Email)));

        // Assert - every answer is the same, and only three links were created and emailed
        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Accepted, response.StatusCode));
        Assert.Equal(3, _emails.Messages.Count(message => message.To == user.Email));
    }

    [Fact]
    public async Task ResetPassword_ReusedToken_Returns400()
    {
        // Arrange
        var user = await RegisterUserAsync();
        var token = await RequestTokenAsync(user.Email);
        Assert.Equal(HttpStatusCode.NoContent, (await ResetPasswordAsync(token, NewPassword)).StatusCode);

        // Act
        var response = await ResetPasswordAsync(token, "AnotherPassword789!");

        // Assert - the link is used up, and the password from the first reset is still the one that works
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(user.UserName, NewPassword)).StatusCode);
    }

    [Fact]
    public async Task ResetPassword_UnknownToken_Returns400WithGenericMessage()
    {
        // Act
        var response = await ResetPasswordAsync("this-token-was-never-issued", NewPassword);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("invalid or has expired", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ResetPassword_ExpiredToken_Returns400AndKeepsThePassword()
    {
        // Arrange - a token that expired a minute ago, stored the way the service stores it
        var user = await RegisterUserAsync();
        const string token = "expired-token-for-the-test";
        await StoreTokenAsync(user.Email, token, expiresAt: DateTime.UtcNow.AddMinutes(-1));

        // Act
        var response = await ResetPasswordAsync(token, NewPassword);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(user.UserName, OldPassword)).StatusCode);
    }

    [Fact]
    public async Task ResetPassword_UsingOneOfTwoLinks_InvalidatesTheOther()
    {
        // Arrange - two links are outstanding
        var user = await RegisterUserAsync();
        var firstToken = await RequestTokenAsync(user.Email);
        var secondToken = await RequestTokenAsync(user.Email);
        Assert.NotEqual(firstToken, secondToken);

        // Act - using one of them invalidates the other
        Assert.Equal(HttpStatusCode.NoContent, (await ResetPasswordAsync(secondToken, NewPassword)).StatusCode);
        var response = await ResetPasswordAsync(firstToken, "AnotherPassword789!");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ResetPassword_PasswordsDoNotMatch_Returns400AndTheLinkStillWorks()
    {
        // Arrange
        var user = await RegisterUserAsync();
        var token = await RequestTokenAsync(user.Email);

        // Act
        var mismatch = await ResetPasswordAsync(token, NewPassword, "SomethingElse123!");
        var retry = await ResetPasswordAsync(token, NewPassword);

        // Assert - a typo does not use the link up
        Assert.Equal(HttpStatusCode.BadRequest, mismatch.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, retry.StatusCode);
    }

    [Fact]
    public async Task ResetPassword_TooShortPassword_Returns400WithFieldError()
    {
        // Arrange
        var user = await RegisterUserAsync();
        var token = await RequestTokenAsync(user.Email);

        // Act
        var response = await ResetPasswordAsync(token, "short");

        // Assert - [ApiController] rejects it before the service runs, as at registration
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("NewPassword", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData('X', 73)]
    [InlineData('ą', 40)] // 40 chars = 80 UTF-8 bytes
    public async Task ResetPassword_TooLongPassword_Returns400AndKeepsTokenUsable(char character, int length)
    {
        var user = await RegisterUserAsync();
        var token = await RequestTokenAsync(user.Email);
        var tooLong = new string(character, length);

        var rejected = await ResetPasswordAsync(token, tooLong);
        var retry = await ResetPasswordAsync(token, NewPassword);

        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        var body = await rejected.Content.ReadAsStringAsync();
        Assert.Contains("NewPassword", body);
        Assert.Contains(PasswordRules.LengthErrorMessage, body);
        Assert.Equal(HttpStatusCode.NoContent, retry.StatusCode);
    }

    [Fact]
    public async Task ResetPassword_Success_SendsAPasswordChangedNotice()
    {
        // Arrange
        var user = await RegisterUserAsync();
        var token = await RequestTokenAsync(user.Email);

        // Act
        await ResetPasswordAsync(token, NewPassword);

        // Assert
        Assert.Contains(
            _emails.Messages,
            message => message.To == user.Email && message.Subject.Contains("was changed", StringComparison.Ordinal));
    }

    private async Task StoreTokenAsync(string email, string token, DateTime expiresAt)
    {
        using var scope = _factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        var tokens = scope.ServiceProvider.GetRequiredService<IPasswordResetRepository>();
        var tokenService = scope.ServiceProvider.GetRequiredService<ISecureTokenService>();
        var user = await users.FindByEmailAsync(email, CancellationToken.None);

        await tokens.AddAsync(
            new PasswordResetToken
            {
                UserId = user!.Id,
                TokenHash = tokenService.ComputeHash(token),
                CreatedAt = expiresAt.AddMinutes(-30),
                ExpiresAt = expiresAt
            },
            CancellationToken.None);
    }
}
