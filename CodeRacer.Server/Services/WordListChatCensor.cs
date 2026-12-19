using System.Text.RegularExpressions;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Settings;
using Microsoft.Extensions.Options;

namespace CodeRacer.Server.Services;

/// <summary>
/// Censors the words listed in <see cref="ChatOptions.CensoredWords"/>, also when they are
/// disguised in one of the ways <see cref="CensorPattern"/> knows.
/// </summary>
public sealed class WordListChatCensor : IChatCensor
{
    private readonly Regex? _censoredWords;

    public WordListChatCensor(IOptions<ChatOptions> options)
    {
        var patterns = options.Value.CensoredWords.Select(CensorPattern.Create).OfType<string>().ToList();

        if (patterns.Count > 0)
        {
            _censoredWords = new Regex(
                string.Join('|', patterns),
                RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }
    }

    public string Censor(string text) =>
        _censoredWords?.Replace(text, match => Hide(match.Value)) ?? text;

    // Look-alike digits alone are a number, not a disguised word.
    private static string Hide(string found) =>
        found.Any(char.IsLetter) ? new string('*', found.Length) : found;
}
