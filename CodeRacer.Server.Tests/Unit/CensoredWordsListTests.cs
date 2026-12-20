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

    // .NET compiles the pattern on its first use, which must not count towards the time limit.
    [Fact]
    public void FirstMessageAfterStartup_HidesOnlyTheSwearWord()
    {
        Assert.Equal("you ******* legend", CreateCensor().Censor("you fucking legend"));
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
    [InlineData("his/her, he/she, and/or, yes/no, a,b,c, src/utils/class.js, pass/fail, n/a, w/o")]
    [InlineData("it's hit, it's hitting, an alphabet, who read it, as soon as, C until, smart assets")]
    [InlineData("dumb assumption, Jack assembled it, bit check, kur vyksta, kur varžybos, you're tardy")]
    [InlineData("kung fu class, nice kids, not us, nit germ, big gears, as shown, as she, pus system")]
    [InlineData("k = y * s; a[s] = s; c + u + m; f(a, g)")]
    [InlineData("good luck, have fun! gg wp, 1v1? 60 wpm at 98.5% accuracy :)")]
    [InlineData("455, 4 5 5, v4.5.5, 4.5.5, 7.1.7.5, 8*1*3*7, 7 | 1 | 7 | 5")]
    [InlineData("60 wpm @55%, @$5 each, * $5 $5, costs $$")]
    [InlineData("900k, 600ks, 60 wpm, (until then), (untitled), #fa9, fa6, C#, F#, #1")]
    [InlineData("f(k), f(k, g), f<k, s#t, spi(x), List<kite>, a<b && c<k")]
    [InlineData("ｇｏｏｄ ｌｕｃｋ, ① ② ½ ﬁne 𝐠𝐨𝐨𝐝 ｃｌａｓｓ")]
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
    [InlineData("@$$")]
    [InlineData("4$$")]
    [InlineData("@ $ $")]
    [InlineData("@sshole")]
    [InlineData("s#it")]
    [InlineData("sh#t")]
    [InlineData("f#ck")]
    [InlineData("fa99ot")]
    [InlineData("ni66er")]
    [InlineData("fu(k")]
    [InlineData("fu<king")]
    [InlineData("ｆｕｃｋ")]
    [InlineData("ＦＵＣＫ")]
    [InlineData("ⓕⓤⓒⓚ")]
    [InlineData("ｓ ｈ ｉ ｔ")]
    [InlineData("𝐟𝐮𝐜𝐤𝐢𝐧𝐠")]
    [InlineData("d1ck")]
    [InlineData("wh0re")]
    [InlineData("k u r v a")]
    [InlineData("kill yourself")]
    [InlineData("killyourself")]
    [InlineData("k i l l y o u r s e l f")]
    [InlineData("f.u.c.k.i.n.g")]
    [InlineData("f/u/c/k")]
    [InlineData("f ucking")]
    [InlineData("fuc king")]
    [InlineData("n igger")]
    [InlineData("n ig gers")]
    [InlineData("n;i;g;g;e;r;s")]
    [InlineData("s=h=i=t")]
    [InlineData("nig.ger")]
    [InlineData("n,i,g,g,e,r")]
    [InlineData("as\u0301s\u0301")]
    [InlineData("šudas")]
    [InlineData("šūdas")]
    public void SwearWord_IsHidden(string word)
    {
        Assert.Equal(new string('*', word.Length), Censor.Censor(word));
    }
}
