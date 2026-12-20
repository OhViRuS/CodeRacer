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
    // A safety net: ordinary messages take well under a millisecond.
    private static readonly TimeSpan MatchTimeout = TimeSpan.FromMilliseconds(250);

    private static readonly Regex TwoDollarSigns = new(@"\$[^\p{L}\p{N}]*\$", RegexOptions.CultureInvariant);

    private readonly Regex? _censoredWords;

    public WordListChatCensor(IOptions<ChatOptions> options)
    {
        var patterns = options.Value.CensoredWords.Select(CensorPattern.Create).OfType<string>().ToList();

        if (patterns.Count > 0)
        {
            _censoredWords = new Regex(
                string.Join('|', patterns),
                RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
                MatchTimeout);

            // .NET compiles the pattern on its first use, which alone can take longer than the limit.
            // Doing that here keeps the first real message from being hidden completely.
            Censor(string.Join(' ', options.Value.CensoredWords));
        }
    }

    public string Censor(string text)
    {
        if (_censoredWords is null)
        {
            return text;
        }

        try
        {
            var censored = text.ToCharArray();
            foreach (Match match in _censoredWords.Matches(StyledLetters.ToPlain(text)))
            {
                if (IsDisguisedWord(match.Value))
                {
                    censored.AsSpan(match.Index, match.Length).Fill('*');
                }
            }

            return new string(censored);
        }
        catch (RegexMatchTimeoutException)
        {
            // The text could not be checked, so none of it is shown to players who want censoring.
            return new string('*', text.Length);
        }
    }

    // Without any letters it is usually a number or a price, such as 4.5.5 or @$5, which stays visible.
    // Two dollar signs with no digit between them, as in @$$, are not.
    private static bool IsDisguisedWord(string found) =>
        found.Any(char.IsLetter) || TwoDollarSigns.IsMatch(found);
}
