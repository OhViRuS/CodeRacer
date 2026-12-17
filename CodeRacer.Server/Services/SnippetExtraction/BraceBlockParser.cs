using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;

namespace CodeRacer.Server.Services.SnippetExtraction;

/// <summary>
/// Finds method and function bodies in brace-based languages (C#, C++, JavaScript).
/// It only walks the file: where a method starts is decided by the <see cref="IBlockStartFinder"/>
/// and where it ends by the <see cref="IBlockEndFinder"/>, both injected.
/// </summary>
public sealed class BraceBlockParser(IBlockStartFinder blockStartFinder, IBlockEndFinder blockEndFinder)
    : ICodeBlockParser
{
    private readonly IBlockStartFinder _blockStartFinder =
        blockStartFinder ?? throw new ArgumentNullException(nameof(blockStartFinder));

    private readonly IBlockEndFinder _blockEndFinder =
        blockEndFinder ?? throw new ArgumentNullException(nameof(blockEndFinder));

    public IReadOnlyCollection<ProgrammingLanguage> SupportedLanguages { get; } =
    [
        ProgrammingLanguage.CSharp,
        ProgrammingLanguage.Cpp,
        ProgrammingLanguage.JavaScript
    ];

    public IEnumerable<string> FindBlocks(IReadOnlyList<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        return FindBlocksIterator(lines);
    }

    // Separate from FindBlocks so the null check runs immediately, not on first enumeration.
    private IEnumerable<string> FindBlocksIterator(IReadOnlyList<string> lines)
    {
        for (int i = 0; i < lines.Count; i++)
        {
            if (!_blockStartFinder.TryFindOpeningBrace(lines, i, out int openingBraceLine)
                || !_blockEndFinder.TryFindClosingBrace(lines, openingBraceLine, out int endLine))
            {
                continue;
            }

            yield return string.Join("\n", lines.Skip(i).Take(endLine - i + 1));

            // Continue after the block, so methods nested inside it are not returned again.
            i = endLine;
        }
    }
}
