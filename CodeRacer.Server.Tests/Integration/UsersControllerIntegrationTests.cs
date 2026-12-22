using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CodeRacer.Server.Dtos;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CodeRacer.Server.Tests.Integration;

/// <summary>
/// Integration tests for UsersController.
/// Runs the real ASP.NET Core pipeline (routing, validation, JSON, DI, JWT) in memory
/// with WebApplicationFactory, against an isolated PostgreSQL Testcontainer.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class UsersControllerIntegrationTests
{
    private readonly CodeRacerWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public UsersControllerIntegrationTests(CodeRacerWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Register_ValidRequest_Returns201()
    {
        // Arrange
        var request = new RegisterUserRequest(
            "testuser" + Guid.NewGuid().ToString()[..8],
            "test" + Guid.NewGuid().ToString()[..8] + "@example.com",
            "ValidPassword123!",
            "ValidPassword123!"
        );

        // Act
        var response = await _client.PostAsJsonAsync("/api/users/register", request);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<AuthenticationResponse>();
        Assert.NotNull(result);
        Assert.NotEmpty(result.Token);
        Assert.NotNull(result.User);
        Assert.Equal(request.UserName, result.User.UserName);
        Assert.Equal(request.Email, result.User.Email);
    }

    [Fact]
    public async Task Register_InvalidRequest_Returns400()
    {
        // Arrange
        var request = new RegisterUserRequest(
            "testuser",
            "test@example.com",
            "short",
            "short"
        );

        // Act
        var response = await _client.PostAsJsonAsync("/api/users/register", request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("")]
    public async Task Register_InvalidEmail_Returns400WithFieldError(string email)
    {
        // Arrange
        var request = new RegisterUserRequest("user" + Guid.NewGuid().ToString()[..8], email, "ValidPassword123!", "ValidPassword123!");

        // Act
        var response = await _client.PostAsJsonAsync("/api/users/register", request);

        // Assert - [ApiController] rejects it before the service runs
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Email", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Register_UserNameWithAt_Returns400()
    {
        // Arrange
        var request = new RegisterUserRequest("alice@example.com", "a" + Guid.NewGuid().ToString()[..8] + "@example.com", "ValidPassword123!", "ValidPassword123!");

        // Act
        var response = await _client.PostAsJsonAsync("/api/users/register", request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Register_ReservedGuestEmail_Returns400()
    {
        // Arrange
        var request = new RegisterUserRequest("u" + Guid.NewGuid().ToString()[..8], "guest@coderacer.local", "ValidPassword123!", "ValidPassword123!");

        // Act
        var response = await _client.PostAsJsonAsync("/api/users/register", request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Register_SameNameDifferentCase_Returns400()
    {
        // Arrange
        var name = "CaseUser" + Guid.NewGuid().ToString()[..8];
        var first = new RegisterUserRequest(name, "c1" + Guid.NewGuid().ToString()[..8] + "@example.com", "ValidPassword123!", "ValidPassword123!");
        var second = new RegisterUserRequest(name.ToLowerInvariant(), "c2" + Guid.NewGuid().ToString()[..8] + "@example.com", "ValidPassword123!", "ValidPassword123!");

        // Act
        var firstResponse = await _client.PostAsJsonAsync("/api/users/register", first);
        var secondResponse = await _client.PostAsJsonAsync("/api/users/register", second);

        // Assert
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, secondResponse.StatusCode);
    }

    [Fact]
    public async Task Register_ReservedGuestName_Returns400()
    {
        // Arrange
        var request = new RegisterUserRequest("Guest", "g" + Guid.NewGuid().ToString()[..8] + "@example.com", "ValidPassword123!", "ValidPassword123!");

        // Act
        var response = await _client.PostAsJsonAsync("/api/users/register", request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Login_AsGuestAfterGuestSave_Returns401()
    {
        // Arrange - a guest save creates the Guest account
        var snippetsResponse = await _client.GetFromJsonAsync<List<SnippetIdOnly>>("/api/codesnippets");
        var save = new SaveRaceResultRequest(snippetsResponse![0].Id, TimeSpan.FromSeconds(30), 80, 95, 1);
        Assert.Equal(HttpStatusCode.Created, (await _client.PostAsJsonAsync("/api/raceresults", save)).StatusCode);

        // Act
        var response = await _client.PostAsJsonAsync("/api/users/login", new LoginRequest("Guest", "GUEST_ACCOUNT"));

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private sealed record SnippetIdOnly(Guid Id);

    [Fact]
    public async Task Register_DuplicateUsername_Returns400()
    {
        // Arrange
        var username = "uniqueuser" + Guid.NewGuid().ToString()[..8];
        var request1 = new RegisterUserRequest(
            username,
            "first@example.com",
            "ValidPassword123!",
            "ValidPassword123!"
        );
        var request2 = new RegisterUserRequest(
            username,
            "second@example.com",
            "ValidPassword123!",
            "ValidPassword123!"
        );

        // Act
        var response1 = await _client.PostAsJsonAsync("/api/users/register", request1);
        var response2 = await _client.PostAsJsonAsync("/api/users/register", request2);

        // Assert
        Assert.Equal(HttpStatusCode.Created, response1.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, response2.StatusCode);
    }

    [Fact]
    public async Task Login_CorrectCredentials_Returns200()
    {
        // Arrange - Register first
        var username = "loginuser" + Guid.NewGuid().ToString()[..8];
        var email = "login" + Guid.NewGuid().ToString()[..8] + "@example.com";
        var password = "ValidPassword123!";
        var registerRequest = new RegisterUserRequest(username, email, password, password);
        await _client.PostAsJsonAsync("/api/users/register", registerRequest);

        // Act - Login
        var loginRequest = new LoginRequest(username, password);
        var response = await _client.PostAsJsonAsync("/api/users/login", loginRequest);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<AuthenticationResponse>();
        Assert.NotNull(result);
        Assert.NotEmpty(result.Token);
        Assert.Equal(username, result.User.UserName);
    }

    [Fact]
    public async Task Login_IncorrectPassword_Returns401()
    {
        // Arrange - Register first
        var username = "wrongpass" + Guid.NewGuid().ToString()[..8];
        var email = "wrong" + Guid.NewGuid().ToString()[..8] + "@example.com";
        var registerRequest = new RegisterUserRequest(username, email, "ValidPassword123!", "ValidPassword123!");
        await _client.PostAsJsonAsync("/api/users/register", registerRequest);

        // Act - Login with wrong password
        var loginRequest = new LoginRequest(username, "WrongPassword123!");
        var response = await _client.PostAsJsonAsync("/api/users/login", loginRequest);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetProfile_ExistingUser_Returns200WithoutEmail()
    {
        // Arrange - Register and get user ID
        var registerRequest = new RegisterUserRequest(
            "profileuser" + Guid.NewGuid().ToString()[..8],
            "profile" + Guid.NewGuid().ToString()[..8] + "@example.com",
            "ValidPassword123!",
            "ValidPassword123!"
        );
        var registerResponse = await _client.PostAsJsonAsync("/api/users/register", registerRequest);
        var authResponse = await registerResponse.Content.ReadFromJsonAsync<AuthenticationResponse>();

        // Act
        var response = await _client.GetAsync($"/api/users/{authResponse!.User.Id}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(registerRequest.Email, json);
        var profile = await response.Content.ReadFromJsonAsync<PublicUserDto>();
        Assert.NotNull(profile);
        Assert.Equal(authResponse.User.Id, profile.Id);
        Assert.Equal(authResponse.User.UserName, profile.UserName);
    }

    [Fact]
    public async Task GetOwnProfile_WithToken_Returns200WithEmail()
    {
        // Arrange
        var registerRequest = new RegisterUserRequest(
            "meuser" + Guid.NewGuid().ToString()[..8],
            "me" + Guid.NewGuid().ToString()[..8] + "@example.com",
            "ValidPassword123!",
            "ValidPassword123!"
        );
        var registerResponse = await _client.PostAsJsonAsync("/api/users/register", registerRequest);
        var authResponse = await registerResponse.Content.ReadFromJsonAsync<AuthenticationResponse>();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/users/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", authResponse!.Token);

        // Act
        var response = await _client.SendAsync(request);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = await response.Content.ReadFromJsonAsync<UserDto>();
        Assert.Equal(authResponse.User.Id, me!.Id);
        Assert.Equal(registerRequest.Email, me.Email);
    }

    [Fact]
    public async Task GetOwnProfile_NoToken_Returns401()
    {
        // Act
        var response = await _client.GetAsync("/api/users/me");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetProfile_NonExistentUser_Returns404()
    {
        // Act
        var response = await _client.GetAsync($"/api/users/{Guid.NewGuid()}");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetStatistics_ExistingUser_Returns200()
    {
        // Arrange - Register user
        var registerRequest = new RegisterUserRequest(
            "statsuser" + Guid.NewGuid().ToString()[..8],
            "stats" + Guid.NewGuid().ToString()[..8] + "@example.com",
            "ValidPassword123!",
            "ValidPassword123!"
        );
        var registerResponse = await _client.PostAsJsonAsync("/api/users/register", registerRequest);
        var authResponse = await registerResponse.Content.ReadFromJsonAsync<AuthenticationResponse>();

        // Act
        var response = await _client.GetAsync($"/api/users/{authResponse!.User.Id}/statistics");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var stats = await response.Content.ReadFromJsonAsync<UserStatisticsDto>();
        Assert.NotNull(stats);
        Assert.Equal(authResponse.User.Id, stats.UserId);
        Assert.Equal(0, stats.TotalRaces); // No races yet
        Assert.Null(stats.FirstRaceDate);
    }

    [Fact]
    public async Task GetOwnProfileDashboard_NoToken_Returns401()
    {
        var response = await _client.GetAsync("/api/users/me/profile");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetOwnProfileDashboard_NewUser_Returns200WithUnratedEmptyProfile()
    {
        var registerRequest = new RegisterUserRequest(
            "dashnew" + Guid.NewGuid().ToString("N")[..8],
            "dashnew" + Guid.NewGuid().ToString("N")[..8] + "@example.com",
            "ValidPassword123!",
            "ValidPassword123!"
        );
        var registerResponse = await _client.PostAsJsonAsync("/api/users/register", registerRequest);
        var auth = await registerResponse.Content.ReadFromJsonAsync<AuthenticationResponse>();
        Assert.NotNull(auth);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/users/me/profile");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var profile = await response.Content.ReadFromJsonAsync<UserProfileDto>();
        Assert.NotNull(profile);
        Assert.Equal(auth.User.Id, profile.User.Id);
        Assert.Equal("Unrated", profile.SkillLevel);
        Assert.Equal(0, profile.Statistics.TotalRaces);
        Assert.Null(profile.LeaderboardRank.Rank);
        Assert.Empty(profile.Trend);
        Assert.Empty(profile.LanguageStats);
        Assert.Empty(profile.RecentResults);
    }

    [Fact]
    public async Task GetOwnProfileDashboard_WithRaces_ReturnsProfileAndSqlLeaderboardRankMatchingLeaderboard()
    {
        var snippets = await _client.GetFromJsonAsync<List<SnippetIdOnly>>("/api/codesnippets");
        Assert.NotNull(snippets);
        Assert.NotEmpty(snippets);
        var snippetId = snippets[0].Id;

        var registerRequest = new RegisterUserRequest(
            "dashracer" + Guid.NewGuid().ToString("N")[..8],
            "dashracer" + Guid.NewGuid().ToString("N")[..8] + "@example.com",
            "ValidPassword123!",
            "ValidPassword123!"
        );
        var registerResponse = await _client.PostAsJsonAsync("/api/users/register", registerRequest);
        var auth = await registerResponse.Content.ReadFromJsonAsync<AuthenticationResponse>();
        Assert.NotNull(auth);

        using var saveFirst = new HttpRequestMessage(HttpMethod.Post, "/api/raceresults")
        {
            Content = JsonContent.Create(new SaveRaceResultRequest(snippetId, TimeSpan.FromSeconds(24), 78, 96, 1))
        };
        saveFirst.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        Assert.Equal(HttpStatusCode.Created, (await _client.SendAsync(saveFirst)).StatusCode);

        using var saveSecond = new HttpRequestMessage(HttpMethod.Post, "/api/raceresults")
        {
            Content = JsonContent.Create(new SaveRaceResultRequest(snippetId, TimeSpan.FromSeconds(20), 86, 98, 0))
        };
        saveSecond.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        Assert.Equal(HttpStatusCode.Created, (await _client.SendAsync(saveSecond)).StatusCode);

        using var profileRequest = new HttpRequestMessage(HttpMethod.Get, "/api/users/me/profile");
        profileRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);

        var response = await _client.SendAsync(profileRequest);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var profile = await response.Content.ReadFromJsonAsync<UserProfileDto>();
        Assert.NotNull(profile);
        Assert.Equal(2, profile.Statistics.TotalRaces);
        Assert.Equal(86, profile.Statistics.BestTypingSpeed);
        Assert.Equal(98, profile.Statistics.BestAccuracy);
        Assert.Equal("Getting started", profile.SkillLevel);
        Assert.Equal(2, profile.Trend.Count);
        Assert.Single(profile.LanguageStats);
        Assert.Equal(2, profile.RecentResults.Count);
        Assert.NotNull(profile.LeaderboardRank.Rank);
        Assert.True(profile.LeaderboardRank.Rank >= 1);

        // Verify the SQL rank returned by GetLeaderboardRankAsync matches the uncached repository leaderboard query.
        using var scope = _factory.Services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<ILeaderboardQueries>();
        var leaderboard = await repository.GetLeaderboardAsync(
            new LeaderboardQuery(
                Enum.Parse<LeaderboardSortBy>(profile.LeaderboardRank.SortBy),
                Enum.Parse<ProgrammingLanguage>(profile.LeaderboardRank.Language),
                Enum.Parse<Difficulty>(profile.LeaderboardRank.Difficulty),
                Limit: 100),
            CancellationToken.None);
        var expectedRank = leaderboard
            .Select((row, index) => (row.UserId, Rank: index + 1))
            .Single(item => item.UserId == auth.User.Id)
            .Rank;
        Assert.Equal(expectedRank, profile.LeaderboardRank.Rank);
    }

    [Fact]
    public async Task GetPublicProfileDashboard_ExistingUser_Returns200WithoutEmailAndWithoutAuth()
    {
        var registerRequest = new RegisterUserRequest(
            "pubdash" + Guid.NewGuid().ToString("N")[..8],
            "pubdash" + Guid.NewGuid().ToString("N")[..8] + "@example.com",
            "ValidPassword123!",
            "ValidPassword123!"
        );
        var registerResponse = await _client.PostAsJsonAsync("/api/users/register", registerRequest);
        var auth = await registerResponse.Content.ReadFromJsonAsync<AuthenticationResponse>();
        Assert.NotNull(auth);

        var response = await _client.GetAsync($"/api/users/{auth.User.Id}/profile");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var rawJson = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain(registerRequest.Email, rawJson);
        var profile = await response.Content.ReadFromJsonAsync<PublicUserProfileDto>();
        Assert.NotNull(profile);
        Assert.Equal(auth.User.Id, profile.User.Id);
        Assert.Equal(auth.User.UserName, profile.User.UserName);
        Assert.Equal("Unrated", profile.SkillLevel);
    }

    [Fact]
    public async Task GetPublicProfileDashboard_GuestAccount_Returns404()
    {
        var response = await _client.GetAsync($"/api/users/{GuestAccount.Id}/profile");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task SearchProfiles_MatchesByUsernameCaseInsensitivelyWithoutEmailOrGuest()
    {
        var prefix = "srch" + Guid.NewGuid().ToString("N")[..6];
        var exact = new RegisterUserRequest(prefix, prefix + "1@example.com", "ValidPassword123!", "ValidPassword123!");
        var prefixed = new RegisterUserRequest(prefix + "Pro", prefix + "2@example.com", "ValidPassword123!", "ValidPassword123!");
        Assert.Equal(HttpStatusCode.Created, (await _client.PostAsJsonAsync("/api/users/register", exact)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await _client.PostAsJsonAsync("/api/users/register", prefixed)).StatusCode);

        var response = await _client.GetAsync($"/api/users/search?query={prefix.ToUpperInvariant()}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var rawJson = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("@example.com", rawJson);
        var results = await response.Content.ReadFromJsonAsync<List<PublicUserDto>>();
        Assert.NotNull(results);
        Assert.Equal(2, results.Count);
        Assert.Equal(exact.UserName, results[0].UserName);
        Assert.Equal(prefixed.UserName, results[1].UserName);
    }

    [Fact]
    public async Task SearchProfiles_ExceedingRateLimit_Returns429()
    {
        using var limitedFactory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["RateLimiting:UserSearch:PermitLimit"] = "2",
                    ["RateLimiting:UserSearch:WindowSeconds"] = "60"
                });
            });
        });
        using var limitedClient = limitedFactory.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await limitedClient.GetAsync("/api/users/search?query=a")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await limitedClient.GetAsync("/api/users/search?query=a")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await limitedClient.GetAsync("/api/users/search?query=a")).StatusCode);
    }

    [Fact]
    public async Task Login_WithEmailInsteadOfUserName_Returns200()
    {
        var account = await IntegrationTestData.RegisterAsync(_client, "emaillogin");

        var response = await _client.PostAsJsonAsync(
            "/api/users/login",
            new LoginRequest(account.User.Email, IntegrationTestData.Password));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<AuthenticationResponse>();
        Assert.Equal(account.User.Id, result!.User.Id);
    }

    [Fact]
    public async Task Login_UnknownUser_Returns401()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/users/login",
            new LoginRequest("nobody" + Guid.NewGuid().ToString("N")[..8], IntegrationTestData.Password));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Register_PasswordsDoNotMatch_Returns400AndCreatesNoAccount()
    {
        var userName = "mismatch" + Guid.NewGuid().ToString("N")[..8];

        var response = await _client.PostAsJsonAsync(
            "/api/users/register",
            new RegisterUserRequest(userName, userName + "@example.com", IntegrationTestData.Password, "Different123!"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var login = await _client.PostAsJsonAsync("/api/users/login", new LoginRequest(userName, IntegrationTestData.Password));
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    [Fact]
    public async Task GetStatistics_UnknownUser_Returns404()
    {
        var response = await _client.GetAsync($"/api/users/{Guid.NewGuid()}/statistics");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task SearchProfiles_BlankQuery_ReturnsNoProfiles(string query)
    {
        var results = await _client.GetFromJsonAsync<List<PublicUserDto>>($"/api/users/search?query={Uri.EscapeDataString(query)}");

        Assert.NotNull(results);
        Assert.Empty(results);
    }

    [Theory]
    [InlineData('A', 73)]
    [InlineData('ą', 40)] // 40 chars = 80 UTF-8 bytes
    public async Task Register_PasswordExceedingMaxBytes_Returns400(char character, int length)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var tooLong = new string(character, length);

        var response = await _client.PostAsJsonAsync(
            "/api/users/register",
            new RegisterUserRequest("longpw" + suffix, "longpw" + suffix + "@example.com", tooLong, tooLong));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Password", body);
        Assert.Contains(PasswordRules.LengthErrorMessage, body);
    }

    [Fact]
    public async Task Login_LegacyPasswordOverMaxBytes_StillReturns200()
    {
        var legacyPassword = new string('P', 80);
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var userName = "legacypw" + suffix;

        using (var scope = _factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<IUserRepository>();
            await users.AddAsync(
                new User
                {
                    Id = Guid.NewGuid(),
                    UserName = userName,
                    Email = userName + "@example.com",
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword(legacyPassword),
                    CreatedAt = DateTime.UtcNow
                },
                CancellationToken.None);
        }

        // Accounts registered before the 72-byte limit must still be able to sign in.
        var login = await _client.PostAsJsonAsync(
            "/api/users/login",
            new LoginRequest(userName, legacyPassword));

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }
}
