using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Repositories;
using CodeRacer.Server.Services;
using CodeRacer.Server.Services.SnippetExtraction;

namespace CodeRacer.Server.Startup;

/// <summary>Code snippets: stored ones, and ones extracted from files that players import.</summary>
public static class SnippetSetup
{
    public static IServiceCollection AddCodeRacerSnippets(this IServiceCollection services)
    {
        services.AddScoped<ICodeSnippetRepository, CodeSnippetRepository>();
        services.AddScoped<ICodeSnippetProvider>(sp => sp.GetRequiredService<ICodeSnippetRepository>());

        services.AddSingleton<ISourceFileImporter, SourceFileImporter>();
        // Snippet extraction: one parser per language family, plus a shared formatter and filter.
        services.AddSingleton<IBlockStartFinder, MethodSignatureFinder>();
        services.AddSingleton<IBlockEndFinder, StructuralBraceMatcher>();
        services.AddSingleton<ICodeBlockParser, BraceBlockParser>();
        services.AddSingleton<ICodeBlockParser, PythonBlockParser>();
        services.AddSingleton<ISnippetFormatter, DedentSnippetFormatter>();
        services.AddSingleton<ISnippetFilter, LineCountSnippetFilter>();
        services.AddSingleton<ISourceSnippetExtractor, SourceSnippetExtractor>();
        return services;
    }
}
