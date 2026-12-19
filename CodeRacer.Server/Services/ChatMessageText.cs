using System.Globalization;
using System.Text;

namespace CodeRacer.Server.Services;

/// <summary>Turns what a player typed into the single line of text that is sent to the lobby.</summary>
internal static class ChatMessageText
{
    // Characters that count as letters or symbols but are drawn as nothing: Hangul fillers and the blank Braille pattern.
    private const string BlankCharacters = "\u115F\u1160\u2800\u3164\uFFA0";

    /// <summary>
    /// Replaces line breaks and other control characters with spaces and trims the result. Returns an
    /// empty text when nothing in it would be visible. Invisible characters next to visible ones stay,
    /// because emoji and some languages need them.
    /// </summary>
    public static string Clean(string? text)
    {
        var line = string.Concat((text ?? "").Select(character => IsLineBreakOrControl(character) ? ' ' : character)).Trim();

        return line.EnumerateRunes().Any(IsVisible) ? line : "";
    }

    private static bool IsLineBreakOrControl(char character) =>
        char.GetUnicodeCategory(character) is UnicodeCategory.Control
            or UnicodeCategory.LineSeparator
            or UnicodeCategory.ParagraphSeparator;

    private static bool IsVisible(Rune rune) =>
        Rune.GetUnicodeCategory(rune) is not (UnicodeCategory.SpaceSeparator
            or UnicodeCategory.Format
            or UnicodeCategory.NonSpacingMark)
        && !BlankCharacters.Contains(rune.ToString(), StringComparison.Ordinal);
}
