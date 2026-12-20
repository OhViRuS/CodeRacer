using System.Text;

namespace CodeRacer.Server.Services;

/// <summary>
/// Turns a word of the censored words list into a regular expression that also finds the usual
/// ways to disguise it:
/// <list type="bullet">
/// <item>look-alike characters, accents and invisible characters: sh1t, $hit, shít, sh*t, sh#t</item>
/// <item>repeated letters: shiiit</item>
/// <item>split words: s h i t, s.h.i.t and, for words of four letters or more, s+h+i+t and sh.it</item>
/// <item>for entries marked with ~, spaces anywhere in the word: sh it, s hit</item>
/// </list>
/// The words of an entry such as "kill yourself" may each be disguised in their own way.
/// The word must start where a word starts in the text, so "push it" is not mistaken for one.
/// </summary>
internal static class CensorPattern
{
    private const char PrefixMarker = '*';
    private const char IgnoreSpacesMarker = '~';
    private const int MinLongWordLength = 4;

    private const string LetterOrDigit = @"[\p{L}\p{N}]";
    private const string Punctuation = @"._\-',/";

    // Zero-width characters, and accents typed as a separate character after their letter.
    private const string Invisible = @"\p{Cf}\p{Mn}";

    private const string WordStart = $"(?<!{LetterOrDigit}[{Invisible}]*)";
    private const string WordEnd = $"(?![{Invisible}]*{LetterOrDigit})";
    private const string JoinedLongerForms = $@"[\p{{L}}\p{{N}}{Invisible}]*";

    // What may stand between two letters of a word, from the strictest to the loosest.
    private const string PunctuationGap = $"[{Punctuation}][{Punctuation}{Invisible}]*";
    private const string SeparatorGap = $@"[\s{Punctuation}][\s{Punctuation}{Invisible}]*";

    // At most three symbols: some also stand for letters, so a long row of them could be read in so many
    // ways that checking it would take very long.
    private const string AnySymbolGap =
        $@"(?:{SeparatorGap}|[^\p{{L}}\p{{N}}{Invisible}][^\p{{L}}\p{{N}}]{{0,2}})";

    // Characters used in place of a letter; the last ones of most groups are Cyrillic or Greek twins.
    private static readonly Dictionary<char, string> LookAlikes = new()
    {
        ['a'] = "4@*\u0430\u03B1",
        ['b'] = "8",
        ['c'] = "\u0441",
        ['e'] = "3*\u20AC\u0435",
        ['i'] = "1|*\u0456",
        ['k'] = "\u043A\u03BA",
        ['l'] = "1|",
        ['o'] = "0*\u043E\u03BF",
        ['p'] = "\u0440",
        ['s'] = "5$\u0455",
        ['t'] = "7",
        ['u'] = "v*",
        ['x'] = "\u0445",
        ['y'] = "\u0443",
        ['z'] = "2"
    };

    // Characters that are used in place of a letter too, but are too common in numbers and code to be
    // read as one everywhere: 900k, (until, C#. They count only inside a long word.
    private static readonly Dictionary<char, string> LookAlikesInsideLongWords = new()
    {
        ['a'] = "#",
        ['c'] = "(<",
        ['e'] = "#",
        ['g'] = "69",
        ['h'] = "#",
        ['i'] = "#",
        ['o'] = "#",
        ['u'] = "#"
    };

    private static readonly ILookup<char, char> AccentedLetters = Enumerable
        .Range('\u00C0', '\u024F' - '\u00C0' + 1)
        .Select(code => (char)code)
        .Where(char.IsLower)
        .ToLookup(letter => letter.ToString().Normalize(NormalizationForm.FormD)[0]);

    /// <summary>Builds the pattern for one list entry, or returns null when it holds no word.</summary>
    public static string? Create(string? entry)
    {
        var trimmed = (entry ?? "").Trim();
        var isPrefix = trimmed.EndsWith(PrefixMarker);
        var ignoresSpaces = trimmed.StartsWith(IgnoreSpacesMarker);
        var words = trimmed
            .TrimStart(IgnoreSpacesMarker)
            .TrimEnd(PrefixMarker)
            .ToLowerInvariant()
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        if (words.Length == 0)
        {
            // An empty prefix would match, and so censor, every word.
            return null;
        }

        var firstWords = words[..^1].Select(word => AnyForm(word, ignoresSpaces, "", "") + AnySymbolGap);
        var lastWord = isPrefix
            ? AnyForm(words[^1], ignoresSpaces, SpacedLongerForms(words[^1]), JoinedLongerForms)
            : AnyForm(words[^1], ignoresSpaces, WordEnd, WordEnd);

        return WordStart + string.Concat(firstWords) + lastWord;
    }

    // Spaced goes first: Joined also accepts s.h.i.t, but would then stop at the dot of s.h.i.t.t.y.
    private static string AnyForm(string word, bool ignoresSpaces, string spacedEnding, string joinedEnding) =>
        $"(?:{Spaced(word)}{spacedEnding}|{Joined(word, ignoresSpaces)}{joinedEnding})";

    // Letters next to each other, split in some places at most. A doubled letter must be at least doubled
    // in the text too, so that a listed word does not match a harmless one with a single letter.
    private static string Joined(string word, bool ignoresSpaces)
    {
        var gap = ignoresSpaces ? $"(?:{SeparatorGap})?"
            : IsLongWord(word) ? $"(?:{PunctuationGap})?"
            : "";

        return string.Join(gap, RepeatableLetters(word));
    }

    // Every letter on its own, which normal text hardly ever has, so more can stand between them.
    private static string Spaced(string word) =>
        string.Join(SpacedGap(word), RepeatableLetters(word));

    private static IEnumerable<string> RepeatableLetters(string word) =>
        word.Select(letter => $"{Letter(letter, IsLongWord(word))}+");

    private static string SpacedLongerForms(string word) =>
        $"(?:{SpacedGap(word)}{LetterOrDigit}[{Invisible}]*{WordEnd})*{WordEnd}";

    private static string SpacedGap(string word) => IsLongWord(word) ? AnySymbolGap : SeparatorGap;

    // Short words appear by accident too easily, as in "k = y * s" or "f(k)".
    private static bool IsLongWord(string word) => word.Length >= MinLongWordLength;

    // One letter in any of its forms, with the invisible characters that follow it.
    private static string Letter(char letter, bool isInLongWord)
    {
        var characters = letter + LookAlikes.GetValueOrDefault(letter, "") + string.Concat(AccentedLetters[letter]);
        var forms = new List<string> { $"[{string.Concat(characters.Distinct().Select(Escape))}]" };

        if (letter == 'i')
        {
            // '!' stands for an i only inside a word; at the end it is an exclamation mark.
            forms.Add($"!(?=[{Invisible}]*{LetterOrDigit})");
        }

        if (isInLongWord && LookAlikesInsideLongWords.TryGetValue(letter, out var insideOnly))
        {
            forms.Add($"(?<={LetterOrDigit}[{Invisible}]*)[{string.Concat(insideOnly.Select(Escape))}](?=[{Invisible}]*{LetterOrDigit})");
        }

        var decomposed = letter.ToString().Normalize(NormalizationForm.FormD);
        if (decomposed.Length > 1)
        {
            // A listed š is also found when it is typed as an s followed by a separate caron.
            forms.Add(string.Concat(decomposed.Select(Escape)));
        }

        return $"(?:(?:{string.Join('|', forms)})[{Invisible}]*)";
    }

    private static string Escape(char character) => $@"\u{(int)character:X4}";
}
