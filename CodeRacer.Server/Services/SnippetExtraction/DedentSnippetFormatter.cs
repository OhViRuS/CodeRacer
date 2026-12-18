using CodeRacer.Server.Interfaces;

namespace CodeRacer.Server.Services.SnippetExtraction;

/// <summary>
/// Removes the indentation of the block's first line from every line, so a method that was
/// nested inside a class starts at column 0, then trims leading and trailing blank space.
/// </summary>
public sealed class DedentSnippetFormatter : ISnippetFormatter
{
    public string Format(string code)
    {
        ArgumentNullException.ThrowIfNull(code);

        string[] lines = code
            .Replace("\r\n", "\n")
            .Replace('\r', '\n')
            .Split('\n');

        string firstLine = lines[0];
        int indentationLength = firstLine.Length - firstLine.TrimStart().Length;
        string indentation = firstLine[..indentationLength];

        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].StartsWith(indentation, StringComparison.Ordinal))
            {
                lines[i] = lines[i][indentation.Length..];
            }
        }

        return string.Join("\n", lines).Trim();
    }
}
