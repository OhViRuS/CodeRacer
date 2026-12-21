using System.Net.Http.Headers;
using System.Net.Http.Json;
using CodeRacer.Server.Dtos;
using CodeRacer.Server.Models;

namespace CodeRacer.Server.Tests.Integration;

/// <summary>Creates the accounts and snippets that integration tests need, through the real API.</summary>
public static class IntegrationTestData
{
    public const string Password = "ValidPassword123!";

    /// <summary>Registers a new account with a unique name and returns its token and data.</summary>
    public static async Task<AuthenticationResponse> RegisterAsync(HttpClient client, string prefix = "player")
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var response = await client.PostAsJsonAsync(
            "/api/users/register",
            new RegisterUserRequest(prefix + suffix, prefix + suffix + "@example.com", Password, Password));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthenticationResponse>())!;
    }

    /// <summary>Returns a client that sends the given token with every request.</summary>
    public static HttpClient WithToken(HttpClient client, string token)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    /// <summary>Saves a new snippet with unique code and returns it as the API stored it.</summary>
    public static async Task<CodeSnippet> CreateSnippetAsync(
        HttpClient client,
        string? codeText = null,
        ProgrammingLanguage language = ProgrammingLanguage.Python)
    {
        var response = await client.PostAsJsonAsync("/api/codesnippets", new CodeSnippet
        {
            CodeText = codeText ?? $"print('race {Guid.NewGuid():N}')",
            Language = language,
            Difficulty = Difficulty.Easy,
            ProgrammingConcept = "Output"
        });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CodeSnippet>())!;
    }
}
