using System.Globalization;
using System.Text;

namespace CodeRacer.Server.Services;

/// <summary>
/// Turns a word of the censored words list into a regular expression that also finds the usual
/// ways to disguise it:
/// <list type="bullet">
/// <item>look-alike characters, accents and invisible characters: sh1t, $hit, shít, sh*t</item>
/// <item>repeated letters: shiiit</item>
/// <item>split words: s h i t, s.h.i.t and, for words of four letters or more, sh.it</item>
/// </list>
/// The words of an entry such as "kill yourself" may each be disguised in their own way.
/// The word must start where a word starts in the text, so "push it" is not mistaken for one.
/// </summary>
internal static class CensorPattern
{
    private const char PrefixMarker = '*';
    private const int MinLengthForPartialSplit = 4;

    private const string LetterOrDigit = @"[\p{L}\p{N}]";
    private const string Punctuation = @"._\-'";

    // Zero-width characters, and accents typed as a separate character after their letter.
    private const string Invisible = @"\p{Cf}\p{Mn}";

    private const string WordStart = $"(?<!{LetterOrDigit}[{Invisible}]*)";
    private const string WordEnd = $"(?![{Invisible}]*{LetterOrDigit})";
    private const string PartialSplitGap = $"(?:[{Punctuation}][{Punctuation}{Invisible}]*)?";
    private const string SplitGap = $@"[\s{Punctuation}][\s{Punctuation}{Invisible}]*";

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
        var words = trimmed
            .TrimEnd(PrefixMarker)
            .ToLowerInvariant()
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        if (words.Length == 0)
        {
            // An empty prefix would match, and so censor, every word.
            return null;
        }

        var joinedEnding = isPrefix ? $@"[\p{{L}}\p{{N}}{Invisible}]*" : WordEnd;
        var spacedEnding = isPrefix
            ? $"(?:{SplitGap}{LetterOrDigit}[{Invisible}]*{WordEnd})*{WordEnd}"
            : WordEnd;

        var firstWords = words[..^1].Select(word => AnyForm(word, "", "") + SplitGap);

        return WordStart + string.Concat(firstWords) + AnyForm(words[^1], spacedEnding, joinedEnding);
    }

    // Spaced goes first: Joined also accepts s.h.i.t, but would then stop at the dot of s.h.i.t.t.y.
    private static string AnyForm(string word, string spacedEnding, string joinedEnding) =>
        $"(?:{Spaced(word)}{spacedEnding}|{Joined(word)}{joinedEnding})";

    // Letters next to each other. A doubled letter must be at least doubled in the text too, so that
    // a listed word does not match a harmless one that differs only by having a single letter.
    private static string Joined(string word)
    {
        var gap = word.Length >= MinLengthForPartialSplit ? PartialSplitGap : "";
        var runs = new List<string>();

        for (var start = 0; start < word.Length;)
        {
            var end = start;
            while (end < word.Length && word[end] == word[start])
            {
                end++;
            }

            runs.Add($"{Letter(word[start])}{{{(end - start).ToString(CultureInfo.InvariantCulture)},}}");
            start = end;
        }

        return string.Join(gap, runs);
    }

    // Every letter on its own: a space is only accepted between single letters.
    private static string Spaced(string word) =>
        string.Join(SplitGap, word.Select(letter => $"{Letter(letter)}+"));

    // One letter in any of its forms, with the invisible characters that follow it.
    private static string Letter(char letter)
    {
        var characters = letter + LookAlikes.GetValueOrDefault(letter, "") + string.Concat(AccentedLetters[letter]);
        var forms = new List<string> { $"[{string.Concat(characters.Distinct().Select(Escape))}]" };

        if (letter == 'i')
        {
            // '!' stands for an i only inside a word; at the end it is an exclamation mark.
            forms.Add($"!(?=[{Invisible}]*{LetterOrDigit})");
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
