using CodeRacer.Server.Models;

namespace CodeRacer.Server.Interfaces;

/// <summary>
/// Finds function or method blocks in source code written in the languages it supports.
/// Each language family has its own parser, so supporting a new language means adding a
/// parser instead of changing <see cref="ISourceSnippetExtractor"/> (Open/Closed Principle).
/// </summary>
public interface ICodeBlockParser
{
    /// <summary>The languages this parser understands.</summary>
    IReadOnlyCollection<ProgrammingLanguage> SupportedLanguages { get; }

    /// <summary>
    /// Returns each block found in <paramref name="lines"/> (line endings already normalized
    /// to <c>\n</c> and split), as the original lines joined with <c>\n</c>, in file order.
    /// Blocks are produced lazily, so the caller can stop as soon as it has enough.
    /// </summary>
    IEnumerable<string> FindBlocks(IReadOnlyList<string> lines);
}
