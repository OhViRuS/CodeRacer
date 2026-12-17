using CodeRacer.Server.Interfaces;

namespace CodeRacer.Server.Services.SnippetExtraction;

/// <summary>
/// Recognises the start of a method: a line with <c>(</c> whose signature (possibly spread over
/// several lines) closes with <c>)</c> and is followed by <c>{</c> on the same or the next
/// non-blank line. Control-flow statements such as <c>if (...)</c> are not methods.
/// </summary>
public sealed class MethodSignatureFinder : IBlockStartFinder
{
    private static readonly string[] ControlFlowKeywords =
    {
        "if",
        "for",
        "foreach",
        "while",
        "switch",
        "catch"
    };

    public bool TryFindOpeningBrace(IReadOnlyList<string> lines, int startLine, out int openingBraceLine)
    {
        ArgumentNullException.ThrowIfNull(lines);

        openingBraceLine = -1;

        string firstLine = lines[startLine].Trim();

        if (!firstLine.Contains('('))
        {
            return false;
        }

        var signatureLines = new List<string>();

        for (int i = startLine; i < lines.Count; i++)
        {
            string line = lines[i].Trim();

            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            signatureLines.Add(line);

            if (!line.Contains(')'))
            {
                continue;
            }

            string signature = string.Join(" ", signatureLines);

            if (!LooksLikeMethodSignature(signature))
            {
                return false;
            }

            if (line.Contains('{'))
            {
                openingBraceLine = i;
                return true;
            }

            int nextLine = i + 1;

            while (nextLine < lines.Count &&
                   string.IsNullOrWhiteSpace(lines[nextLine]))
            {
                nextLine++;
            }

            if (nextLine < lines.Count &&
                lines[nextLine].TrimStart().StartsWith('{'))
            {
                openingBraceLine = nextLine;
                return true;
            }

            return false;
        }

        return false;
    }

    private static bool LooksLikeMethodSignature(string line)
    {
        if (!line.Contains('(') || !line.Contains(')'))
        {
            return false;
        }

        return !ControlFlowKeywords.Any(keyword =>
            line.StartsWith($"{keyword}(", StringComparison.Ordinal) ||
            line.StartsWith($"{keyword} (", StringComparison.Ordinal));
    }
}
