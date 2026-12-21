using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CodeRacer.Server.Data;
using CodeRacer.Server.Dtos;
using CodeRacer.Server.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CodeRacer.Server.Tests.Integration;

/// <summary>
/// Runs GET /api/recommendations through the real HTTP pipeline, JWT authentication, and PostgreSQL database.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class RecommendationsControllerIntegrationTests(CodeRacerWebApplicationFactory factory) : IAsyncLifetime
{
    private readonly CodeRacerWebApplicationFactory _factory = factory;
    private readonly HttpClient _anonymousClient = factory.CreateClient();
    private readonly List<HttpClient> _createdClients = [];
    private readonly List<Guid> _createdSnippetIds = [];
    private readonly List<Guid> _createdUserIds = [];

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        _anonymousClient.Dispose();
        foreach (var client in _createdClients)
        {
            client.Dispose();
        }

        if (_createdSnippetIds.Count == 0 && _createdUserIds.Count == 0)
        {
            return;
        }

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<CodeRacerDbContext>();

        var results = await context.RaceResults
            .Where(result =>
                _createdUserIds.Contains(result.UserId)
                || _createdSnippetIds.Contains(result.CodeSnippetId))
            .ToListAsync();
        context.RaceResults.RemoveRange(results);

        if (_createdSnippetIds.Count > 0)
        {
            var snippets = await context.CodeSnippets
                .Where(snippet => _createdSnippetIds.Contains(snippet.Id))
                .ToListAsync();
            context.CodeSnippets.RemoveRange(snippets);
        }

        await context.SaveChangesAsync();
    }

    [Fact]
    public async Task Get_Unauthenticated_Returns401()
    {
        var response = await _anonymousClient.GetAsync("/api/recommendations");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(11)]
    public async Task Get_InvalidLimit_Returns400(int limit)
    {
        var (client, _) = await CreatePlayerAsync();

        var response = await client.GetAsync($"/api/recommendations?limit={limit}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Get_NewUser_ReturnsStarterRecommendations()
    {
        var (client, _) = await CreatePlayerAsync();

        var response = await client.GetAsync("/api/recommendations?limit=3");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var recommendations = await response.Content.ReadFromJsonAsync<List<ChallengeRecommendationDto>>();
        Assert.NotNull(recommendations);
        Assert.Equal(3, recommendations.Count);
        Assert.All(recommendations, rec =>
        {
            Assert.Equal(RecommendationCategory.Starter, rec.Category);
            Assert.Equal(Difficulty.Easy, rec.Difficulty);
            Assert.False(string.IsNullOrWhiteSpace(rec.Reason));
            Assert.False(string.IsNullOrWhiteSpace(rec.Topic));
        });
        Assert.Equal(recommendations.Count, recommendations.Select(rec => rec.SnippetId).Distinct().Count());
    }

    [Fact]
    public async Task Get_UserWithLowAccuracyRace_RecommendsAccuracyPractice()
    {
        var (client, _) = await CreatePlayerAsync();
        var weakSnippetId = await CreateSnippetAsync(
            ProgrammingLanguage.CSharp,
            Difficulty.Easy,
            $"RecAccuracy {Guid.NewGuid():N}");

        await SaveResultAsync(client, weakSnippetId, typingSpeed: 55, accuracy: 74.0, mistakes: 9);
        await SaveResultAsync(client, weakSnippetId, typingSpeed: 58, accuracy: 78.0, mistakes: 7);

        var recommendations = await client.GetFromJsonAsync<List<ChallengeRecommendationDto>>(
            "/api/recommendations?limit=3");

        Assert.NotNull(recommendations);
        Assert.NotEmpty(recommendations);
        Assert.Equal(RecommendationCategory.AccuracyPractice, recommendations[0].Category);
        Assert.Equal(weakSnippetId, recommendations[0].SnippetId);
    }

    [Fact]
    public async Task Get_UserWhoMasteredEasy_RecommendsHarderSnippetInSameLanguage()
    {
        var (client, _) = await CreatePlayerAsync();
        var easySnippetId = await CreateSnippetAsync(
            ProgrammingLanguage.Python,
            Difficulty.Easy,
            $"RecEasy {Guid.NewGuid():N}");
        await CreateSnippetAsync(
            ProgrammingLanguage.Python,
            Difficulty.Medium,
            $"RecMedium {Guid.NewGuid():N}");

        await SaveResultAsync(client, easySnippetId, typingSpeed: 72, accuracy: 98.5, mistakes: 0);
        await SaveResultAsync(client, easySnippetId, typingSpeed: 76, accuracy: 97.5, mistakes: 1);

        var recommendations = await client.GetFromJsonAsync<List<ChallengeRecommendationDto>>(
            "/api/recommendations?limit=3");

        Assert.NotNull(recommendations);
        var levelUp = Assert.Single(recommendations, rec => rec.Category == RecommendationCategory.LevelUp);
        Assert.Equal(ProgrammingLanguage.Python, levelUp.Language);
        Assert.Equal(Difficulty.Medium, levelUp.Difficulty);
        Assert.NotEqual(Guid.Empty, levelUp.SnippetId);
        Assert.False(string.IsNullOrWhiteSpace(levelUp.Reason));
    }

    private async Task<Guid> CreateSnippetAsync(
        ProgrammingLanguage language,
        Difficulty difficulty,
        string topic)
    {
        var snippetId = Guid.NewGuid();
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<CodeRacerDbContext>();
        context.CodeSnippets.Add(new CodeSnippet
        {
            Id = snippetId,
            CodeText = $"print('{snippetId:N}')",
            Language = language,
            Difficulty = difficulty,
            ProgrammingConcept = topic
        });
        await context.SaveChangesAsync();
        _createdSnippetIds.Add(snippetId);
        return snippetId;
    }

    private async Task<(HttpClient Client, Guid UserId)> CreatePlayerAsync()
    {
        var client = _factory.CreateClient();
        _createdClients.Add(client);

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var register = new RegisterUserRequest(
            "rec" + suffix,
            "rec" + suffix + "@example.com",
            "ValidPassword123!",
            "ValidPassword123!");

        var response = await client.PostAsJsonAsync("/api/users/register", register);
        response.EnsureSuccessStatusCode();
        var auth = await response.Content.ReadFromJsonAsync<AuthenticationResponse>();
        Assert.NotNull(auth);

        _createdUserIds.Add(auth.User.Id);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return (client, auth.User.Id);
    }

    private static async Task SaveResultAsync(
        HttpClient client,
        Guid snippetId,
        double typingSpeed,
        double accuracy,
        int mistakes)
    {
        var request = new SaveRaceResultRequest(
            snippetId,
            TimeSpan.FromSeconds(25),
            typingSpeed,
            accuracy,
            mistakes);

        var response = await client.PostAsJsonAsync("/api/raceresults", request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Get_WithLimitOfOne_ReturnsOnlyOneRecommendation()
    {
        var (client, _) = await CreatePlayerAsync();

        var recommendations = await client.GetFromJsonAsync<List<ChallengeRecommendationDto>>("/api/recommendations?limit=1");

        Assert.Single(recommendations!);
    }
}
