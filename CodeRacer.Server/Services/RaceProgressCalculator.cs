using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models.Multiplayer;

namespace CodeRacer.Server.Services;

/// <summary>
/// Server-side race scoring, so a client cannot report its own progress or speed:
/// progress is the share of the snippet typed correctly from the start, and WPM counts
/// 5 correct characters as one word. Windows line endings are treated like <c>\n</c>.
/// </summary>
public sealed class RaceProgressCalculator : IRaceProgressCalculator
{
    /// <summary>Matches the upper bound accepted for race results (see SaveRaceResultRequest).</summary>
    public const double MaxWpm = 500.0;

    /// <summary>The highest progress shown until the whole snippet matches.</summary>
    public const double MaxUnfinishedProgress = 99.9;

    public RaceProgress Calculate(string snippetText, string typedText, TimeSpan elapsed)
    {
        ArgumentException.ThrowIfNullOrEmpty(snippetText);
        ArgumentNullException.ThrowIfNull(typedText);

        var target = NormalizeLineEndings(snippetText);
        var input = NormalizeLineEndings(typedText);

        var correctCharacters = CountMatchingPrefix(input, target);
        var isCompleted = string.Equals(input, target, StringComparison.Ordinal);
        var progressPercentage = isCompleted
            ? 100.0
            : Math.Min((double)correctCharacters / target.Length * 100.0, MaxUnfinishedProgress);

        var wpm = elapsed.TotalMinutes > 0
            ? Math.Clamp((correctCharacters / 5.0) / elapsed.TotalMinutes, 0, MaxWpm)
            : 0;

        return new RaceProgress(progressPercentage, wpm, isCompleted);
    }

    private static string NormalizeLineEndings(string text) =>
        text.Replace("\r\n", "\n");

    private static int CountMatchingPrefix(string input, string target)
    {
        var maxLength = Math.Min(input.Length, target.Length);
        var count = 0;
        while (count < maxLength && input[count] == target[count])
        {
            count++;
        }

        return count;
    }
}
