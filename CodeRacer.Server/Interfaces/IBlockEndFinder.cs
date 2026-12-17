namespace CodeRacer.Server.Interfaces;

/// <summary>Finds where a brace-delimited block ends.</summary>
public interface IBlockEndFinder
{
    /// <summary>
    /// True when the block whose opening brace is on <paramref name="openingBraceLine"/> is closed;
    /// then <paramref name="endLine"/> is the line with the matching closing brace.
    /// </summary>
    bool TryFindClosingBrace(IReadOnlyList<string> lines, int openingBraceLine, out int endLine);
}
