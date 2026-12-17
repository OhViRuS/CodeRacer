using CodeRacer.Server.Interfaces;

namespace CodeRacer.Server.Services.SnippetExtraction;

/// <summary>
/// Finds the brace that closes a block by counting only structural braces. Braces inside
/// comments, strings, character literals, template strings, verbatim strings and raw strings
/// are ignored, so they cannot end a block early.
/// </summary>
public sealed class StructuralBraceMatcher : IBlockEndFinder
{
    public bool TryFindClosingBrace(IReadOnlyList<string> lines, int openingBraceLine, out int endLine)
    {
        ArgumentNullException.ThrowIfNull(lines);

        // A new state per block, so this class keeps no state between calls and can be shared.
        var state = new LexerState();
        int braceDepth = 0;
        bool foundOpeningBrace = false;

        for (int j = openingBraceLine; j < lines.Count; j++)
        {
            braceDepth += CountStructuralBraces(lines[j], state, out bool hasOpeningBrace);
            foundOpeningBrace |= hasOpeningBrace;

            if (foundOpeningBrace && braceDepth == 0)
            {
                endLine = j;
                return true;
            }
        }

        endLine = -1;
        return false;
    }

    // What the lexer is inside of when a line ends. Block comments, verbatim strings and raw
    // strings can continue on the next line; ordinary strings and characters cannot.
    private sealed class LexerState
    {
        public bool InBlockComment;
        public bool InString;
        public bool InCharacter;
        public bool InTemplateString;
        public bool InVerbatimString;
        public int RawStringQuoteCount;
    }

    private static int CountStructuralBraces(string line, LexerState state, out bool hasOpeningBrace)
    {
        int braceChange = 0;
        bool escaped = false;

        hasOpeningBrace = false;

        for (int i = 0; i < line.Length; i++)
        {
            char character = line[i];

            if (state.InBlockComment)
            {
                if (character == '*' &&
                    i + 1 < line.Length &&
                    line[i + 1] == '/')
                {
                    state.InBlockComment = false;
                    i++;
                }

                continue;
            }

            if (state.RawStringQuoteCount > 0)
            {
                if (character == '"')
                {
                    int quoteCount = CountConsecutiveQuotes(line, i);

                    if (quoteCount >= state.RawStringQuoteCount)
                    {
                        i += state.RawStringQuoteCount - 1;
                        state.RawStringQuoteCount = 0;
                    }
                    else
                    {
                        i += quoteCount - 1;
                    }
                }

                continue;
            }

            if (state.InVerbatimString)
            {
                if (character == '"')
                {
                    if (i + 1 < line.Length &&
                        line[i + 1] == '"')
                    {
                        i++;
                    }
                    else
                    {
                        state.InVerbatimString = false;
                    }
                }

                continue;
            }

            if (state.InString)
            {
                if (escaped)
                {
                    escaped = false;
                }
                else if (character == '\\')
                {
                    escaped = true;
                }
                else if (character == '"')
                {
                    state.InString = false;
                }

                continue;
            }

            if (state.InCharacter)
            {
                if (escaped)
                {
                    escaped = false;
                }
                else if (character == '\\')
                {
                    escaped = true;
                }
                else if (character == '\'')
                {
                    state.InCharacter = false;
                }

                continue;
            }

            if (state.InTemplateString)
            {
                if (escaped)
                {
                    escaped = false;
                }
                else if (character == '\\')
                {
                    escaped = true;
                }
                else if (character == '`')
                {
                    state.InTemplateString = false;
                }

                continue;
            }

            if (character == '/' &&
                i + 1 < line.Length &&
                line[i + 1] == '/')
            {
                break;
            }

            if (character == '/' &&
                i + 1 < line.Length &&
                line[i + 1] == '*')
            {
                state.InBlockComment = true;
                i++;
                continue;
            }

            if (character == '@' &&
                i + 1 < line.Length &&
                line[i + 1] == '"')
            {
                state.InVerbatimString = true;
                i++;
                continue;
            }

            if (character == '"')
            {
                int quoteCount = CountConsecutiveQuotes(line, i);

                if (quoteCount >= 3)
                {
                    state.RawStringQuoteCount = quoteCount;
                    i += quoteCount - 1;
                }
                else
                {
                    state.InString = true;
                }

                continue;
            }

            if (character == '\'')
            {
                state.InCharacter = true;
                continue;
            }

            if (character == '`')
            {
                state.InTemplateString = true;
                continue;
            }

            if (character == '{')
            {
                braceChange++;
                hasOpeningBrace = true;
            }
            else if (character == '}')
            {
                braceChange--;
            }
        }

        // An ordinary string or character literal cannot continue on the next line.
        state.InString = false;
        state.InCharacter = false;

        return braceChange;
    }

    private static int CountConsecutiveQuotes(string line, int startIndex)
    {
        int count = 0;

        while (startIndex + count < line.Length &&
               line[startIndex + count] == '"')
        {
            count++;
        }

        return count;
    }
}
