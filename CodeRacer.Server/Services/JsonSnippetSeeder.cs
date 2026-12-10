using System.Text.Json;
using CodeRacer.Server.Data;
using CodeRacer.Server.Extensions;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace CodeRacer.Server.Services;

/// <summary>
/// Startup seeding: every starter snippet in <c>Data/snippets.json</c> that is not in the CodeSnippets
/// table yet is inserted, and any existing starter snippet matched by Id has its normalized code and
/// metadata (language, difficulty, programming concept) synced with the file. A new snippet whose
/// normalized code already exists under another Id is skipped so nothing is inserted twice.
/// The database stays the only source of snippets; the file is never written to.
/// The path comes from <c>SnippetStorage:FilePath</c> (relative paths start at the content root).
/// </summary>
public class JsonSnippetSeeder(
    CodeRacerDbContext context,
    IConfiguration configuration,
    IHostEnvironment environment) : ISnippetSeeder
{
    private const string DefaultPath = "Data/snippets.json";

    public async Task<int> SeedAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        List<CodeSnippet> starterSnippets = await ReadSnippetsAsync(ResolvePath(), cancellationToken);

        List<CodeSnippet> existing = await context.CodeSnippets
            .ToListAsync(cancellationToken);

        Dictionary<Guid, CodeSnippet> existingById = existing.ToDictionary(snippet => snippet.Id);
        HashSet<string> knownCode = existing.Select(snippet => snippet.CodeText).ToHashSet();

        var missing = new List<CodeSnippet>();
        bool hasChanges = false;

        foreach (CodeSnippet snippet in starterSnippets)
        {
            snippet.CodeText = snippet.CodeText.NormalizeSnippet();
            snippet.ProgrammingConcept = snippet.ProgrammingConcept?.Trim() ?? string.Empty;

            if (existingById.TryGetValue(snippet.Id, out CodeSnippet? stored))
            {
                if (stored.CodeText != snippet.CodeText && !knownCode.Contains(snippet.CodeText))
                {
                    knownCode.Remove(stored.CodeText);
                    stored.CodeText = snippet.CodeText;
                    knownCode.Add(snippet.CodeText);
                    hasChanges = true;
                }

                if (stored.Language != snippet.Language)
                {
                    stored.Language = snippet.Language;
                    hasChanges = true;
                }

                if (stored.Difficulty != snippet.Difficulty)
                {
                    stored.Difficulty = snippet.Difficulty;
                    hasChanges = true;
                }

                if (stored.ProgrammingConcept != snippet.ProgrammingConcept)
                {
                    stored.ProgrammingConcept = snippet.ProgrammingConcept;
                    hasChanges = true;
                }

                continue;
            }

            if (knownCode.Contains(snippet.CodeText))
            {
                continue;
            }

            existingById[snippet.Id] = snippet;
            knownCode.Add(snippet.CodeText);
            missing.Add(snippet);
        }

        if (missing.Count > 0)
        {
            context.CodeSnippets.AddRange(missing);
            hasChanges = true;
        }

        if (hasChanges)
        {
            await context.SaveChangesAsync(cancellationToken);
        }

        return missing.Count;
    }

    private string ResolvePath()
    {
        string configured = configuration["SnippetStorage:FilePath"] ?? DefaultPath;
        return Path.IsPathRooted(configured)
            ? configured
            : Path.Combine(environment.ContentRootPath, configured);
    }

    private static async Task<List<CodeSnippet>> ReadSnippetsAsync(string path, CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException(
                $"The starter snippets file was not found at '{path}'. Make sure snippets.json is copied to the output directory.");
        }

        await using var stream = new FileStream(
            path, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 4096, useAsync: true);

        List<CodeSnippet> snippets =
            await JsonSerializer.DeserializeAsync<List<CodeSnippet>>(stream, cancellationToken: cancellationToken)
            ?? [];

        if (snippets.Any(snippet => snippet.Id == Guid.Empty))
        {
            throw new InvalidOperationException($"'{path}' contains snippets without an Id.");
        }

        return snippets;
    }
}
