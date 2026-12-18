using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;

namespace CodeRacer.Server.Services.SnippetExtraction;

/// <summary>
/// Finds Python function definitions (<c>def</c> and <c>async def</c>). A function ends at the
/// last line before the next non-blank line that is indented as far as the <c>def</c> or less.
/// </summary>
public sealed class PythonBlockParser : ICodeBlockParser
{
    public IReadOnlyCollection<ProgrammingLanguage> SupportedLanguages { get; } =
    [
        ProgrammingLanguage.Python
    ];

    public IEnumerable<string> FindBlocks(IReadOnlyList<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        return FindBlocksIterator(lines);
    }

    // Separate from FindBlocks so the null check runs immediately, not on first enumeration.
    private static IEnumerable<string> FindBlocksIterator(IReadOnlyList<string> lines)
    {
        for (int i = 0; i < lines.Count; i++)
        {
            string trimmedLine = lines[i].TrimStart();

            if (!trimmedLine.StartsWith("def ", StringComparison.Ordinal) &&
                !trimmedLine.StartsWith("async def ", StringComparison.Ordinal))
            {
                continue;
            }

            int functionIndent = lines[i].Length - trimmedLine.Length;
            int endLine = FindFunctionEndLine(lines, i, functionIndent);

            yield return string.Join("\n", lines.Skip(i).Take(endLine - i + 1));

            // Continue after the function, so nested functions are not returned again.
            i = endLine;
        }
    }

    private static int FindFunctionEndLine(IReadOnlyList<string> lines, int defLine, int functionIndent)
    {
        for (int j = defLine + 1; j < lines.Count; j++)
        {
            if (string.IsNullOrWhiteSpace(lines[j]))
            {
                continue;
            }

            int currentIndent = lines[j].Length - lines[j].TrimStart().Length;

            if (currentIndent <= functionIndent)
            {
                return j - 1;
            }
        }

        return lines.Count - 1;
    }
}
