using System.Text;

namespace CodeRacer.Server.Services;

/// <summary>Finds the plain characters behind styled ones, such as ｆ, ⓕ and 𝐟 for f.</summary>
internal static class StyledLetters
{
    private const char ZeroWidthSpace = '\u200B';

    /// <summary>
    /// Returns the text with plain characters in place of styled ones. The result is as long as the
    /// text and every character keeps its position, so what is found in one can be changed in the other.
    /// </summary>
    public static string ToPlain(string text)
    {
        if (Ascii.IsValid(text))
        {
            return text;
        }

        var plain = new StringBuilder(text.Length);
        foreach (var rune in text.EnumerateRunes())
        {
            var character = rune.ToString();
            var folded = character.Normalize(NormalizationForm.FormKC);

            // A symbol such as ½ or ﬁ stands for several characters, which would move the ones after it.
            plain.Append(folded.Length == 1 ? folded.PadRight(character.Length, ZeroWidthSpace) : character);
        }

        return plain.ToString();
    }
}
