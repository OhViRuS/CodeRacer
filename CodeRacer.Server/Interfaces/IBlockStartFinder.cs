namespace CodeRacer.Server.Interfaces;

/// <summary>Decides whether a function or method starts at a given line of brace-based code.</summary>
public interface IBlockStartFinder
{
    /// <summary>
    /// True when a method signature starts at <paramref name="startLine"/>; then
    /// <paramref name="openingBraceLine"/> is the line holding its opening brace.
    /// </summary>
    bool TryFindOpeningBrace(IReadOnlyList<string> lines, int startLine, out int openingBraceLine);
}
