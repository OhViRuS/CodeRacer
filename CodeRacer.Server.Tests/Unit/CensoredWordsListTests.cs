using CodeRacer.Server.Services;
using CodeRacer.Server.Settings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace CodeRacer.Server.Tests.Unit;

/// <summary>
/// Checks the real word list from appsettings.json, so that an entry added later cannot quietly
/// start hiding everyday words.
/// </summary>
public class CensoredWordsListTests
{
    private static readonly WordListChatCensor Censor = CreateCensor();

    private static WordListChatCensor CreateCensor()
    {
        var options = new ChatOptions();
        new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"))
            .Build()
            .GetSection(ChatOptions.SectionName)
            .Bind(options);

        return new WordListChatCensor(Options.Create(options));
    }

    [Theory]
    [InlineData("class pass assign assume assassin assembly bass grass as is")]
    [InlineData("cocktail peacock Hancock cookie clock dickens Dickinson prickly")]
    [InlineData("shiitake shirt sheet shift ship short wish it push it")]
    [InlineData("duck truck luck fudge focus function fork flock")]
    [InlineData("beach batch bite count country county slot salute horse whole")]
    [InlineData("Niger Nigeria niggle snigger retardant pedometer pedestrian")]
    [InlineData("assess assessment access rapped rapping wrapped")]
    [InlineData("grape drape rapeseed rapid therapist spice spicy Pakistan Pakistani")]
    [InlineData("title titan competition Scunthorpe Essex analysis document cucumber")]
    [InlineData("twenty swan wander piston pistachio fig flag tram keys sky skill yourself")]
    [InlineData("good luck, have fun! gg wp, 1v1? 60 wpm at 98.5% accuracy :)")]
    [InlineData("if (a[i] != null && b*b > 0) { x = y | 1; }")]
    public void EverydayText_StaysVisible(string text)
    {
        Assert.Equal(text, Censor.Censor(text));
    }

    [Theory]
    [InlineData("fucking")]
    [InlineData("MOTHERFUCKER")]
    [InlineData("phuck")]
    [InlineData("fck")]
    [InlineData("sh1tty")]
    [InlineData("bullshitting")]
    [InlineData("b1tches")]
    [InlineData("a$$")]
    [InlineData("@sshole")]
    [InlineData("d1ck")]
    [InlineData("wh0re")]
    [InlineData("k u r v a")]
    [InlineData("kill yourself")]
    [InlineData("killyourself")]
    [InlineData("k i l l y o u r s e l f")]
    [InlineData("f.u.c.k.i.n.g")]
    [InlineData("as\u0301s\u0301")]
    [InlineData("šudas")]
    [InlineData("šūdas")]
    public void SwearWord_IsHidden(string word)
    {
        Assert.Equal(new string('*', word.Length), Censor.Censor(word));
    }
}
