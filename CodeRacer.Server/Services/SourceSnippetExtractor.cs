using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;

namespace CodeRacer.Server.Services;

/// <summary>
/// Turns an imported source file into typing challenge snippets. It only coordinates the steps;
/// each step is its own class behind an interface, injected through DI:
/// <list type="number">
/// <item>an <see cref="ICodeBlockParser"/> for the file's language finds the function blocks,</item>
/// <item>the <see cref="ISnippetFormatter"/> turns each block into the text to type,</item>
/// <item>the <see cref="ISnippetFilter"/> keeps only blocks that make a good challenge,</item>
/// </list>
/// and at most <see cref="MaxSnippetCount"/> snippets are returned.
/// Reading and validating the file itself is done earlier, by <see cref="ISourceFileImporter"/>.
/// </summary>
public sealed class SourceSnippetExtractor : ISourceSnippetExtractor
{
    public const int MaxSnippetCount = 50;

    private readonly IReadOnlyDictionary<ProgrammingLanguage, ICodeBlockParser> _parsersByLanguage;
    private readonly ISnippetFormatter _formatter;
    private readonly ISnippetFilter _filter;

    public SourceSnippetExtractor(
        IEnumerable<ICodeBlockParser> parsers,
        ISnippetFormatter formatter,
        ISnippetFilter filter)
    {
        ArgumentNullException.ThrowIfNull(parsers);

        _formatter = formatter ?? throw new ArgumentNullException(nameof(formatter));
        _filter = filter ?? throw new ArgumentNullException(nameof(filter));

        var parsersByLanguage = new Dictionary<ProgrammingLanguage, ICodeBlockParser>();

        foreach (var parser in parsers)
        {
            foreach (var language in parser.SupportedLanguages)
            {
                if (!parsersByLanguage.TryAdd(language, parser))
                {
                    throw new ArgumentException(
                        $"More than one code block parser supports {language}.",
                        nameof(parsers));
                }
            }
        }

        _parsersByLanguage = parsersByLanguage;
    }

    /// <summary>
    /// Extracts suitable typing challenge snippets from source code
    /// based on the programming language. Returns no snippets for a language without a parser.
    /// </summary>
    public IReadOnlyList<ExtractedSourceSnippet> Extract(
        ProgrammingLanguage language,
        string content)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (!_parsersByLanguage.TryGetValue(language, out var parser))
        {
            return [];
        }

        string[] lines = content
            .Replace("\r\n", "\n")
            .Replace('\r', '\n')
            .Split('\n');

        return parser
            .FindBlocks(lines)
            .Select(_formatter.Format)
            .Where(_filter.IsSuitable)
            .Take(MaxSnippetCount)
            .Select(code => new ExtractedSourceSnippet { Code = code })
            .ToList();
    }
}
