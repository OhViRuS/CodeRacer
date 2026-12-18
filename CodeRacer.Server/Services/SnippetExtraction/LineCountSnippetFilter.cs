using CodeRacer.Server.Interfaces;

namespace CodeRacer.Server.Services.SnippetExtraction;

/// <summary>
/// Keeps snippets that are long enough to be a real challenge but short enough to type in
/// one go: between <see cref="MinLineCount"/> and <see cref="MaxLineCount"/> lines.
/// </summary>
public sealed class LineCountSnippetFilter : ISnippetFilter
{
    public const int MinLineCount = 2;
    public const int MaxLineCount = 40;

    public bool IsSuitable(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        int lineCount = code.Count(character => character == '\n') + 1;

        return lineCount >= MinLineCount &&
               lineCount <= MaxLineCount;
    }
}
