using CodeRacer.Server.Services;
using CodeRacer.Server.Settings;
using Microsoft.Extensions.Options;

namespace CodeRacer.Server.Tests.Unit;

public class WordListChatCensorTests
{
    private static WordListChatCensor CreateCensor(params string[] words) =>
        new(Options.Create(new ChatOptions { CensoredWords = words }));

    [Theory]
    [InlineData("darn", "****")]
    [InlineData("Oh DARN, darn!", "Oh ****, ****!")]
    [InlineData("darning", "darning")]
    [InlineData("undarn", "undarn")]
    [InlineData("nothing to hide", "nothing to hide")]
    public void Censor_ExactWord_HidesOnlyThatWord(string text, string expected)
    {
        Assert.Equal(expected, CreateCensor("darn").Censor(text));
    }

    [Theory]
    [InlineData("heck", "****")]
    [InlineData("Hecking good", "******* good")]
    [InlineData("heck1", "*****")]
    [InlineData("check", "check")]
    public void Censor_WordWithAsterisk_AlsoHidesItsLongerForms(string text, string expected)
    {
        Assert.Equal(expected, CreateCensor("heck*").Censor(text));
    }

    [Theory]
    [InlineData("sh1p")]
    [InlineData("$hip")]
    [InlineData("sh!p")]
    [InlineData("sh*p")]
    [InlineData("shíp")]
    [InlineData("sh\u0456p")]
    [InlineData("shiiip")]
    [InlineData("SSHHIIPP")]
    [InlineData("sh.ip")]
    [InlineData("s.h.i.p")]
    [InlineData("s h i p")]
    [InlineData("s  h - 1 p")]
    [InlineData("sh\u200Bip")]
    public void Censor_DisguisedWord_IsHidden(string disguised)
    {
        Assert.Equal(
            $"a {new string('*', disguised.Length)} b",
            CreateCensor("ship").Censor($"a {disguised} b"));
    }

    [Theory]
    [InlineData("push ip")]
    [InlineData("sh ip")]
    [InlineData("wish i passed")]
    [InlineData("shp")]
    public void Censor_LettersOfTheWordSpreadOverOtherWords_AreLeftAlone(string text)
    {
        Assert.Equal(text, CreateCensor("ship").Censor(text));
    }

    [Theory]
    [InlineData("h e c k i n g now", "************* now")]
    [InlineData("h3cking!", "*******!")]
    public void Censor_DisguisedWordWithAsterisk_HidesItsEndingToo(string text, string expected)
    {
        Assert.Equal(expected, CreateCensor("heck*").Censor(text));
    }

    [Fact]
    public void Censor_WordWithADoubledLetter_DoesNotHideTheSingleLetterWord()
    {
        Assert.Equal("a lot of ****", CreateCensor("loot").Censor("a lot of loot"));
    }

    [Fact]
    public void Censor_ExclamationMarkAfterTheWord_Stays()
    {
        Assert.Equal("****!", CreateCensor("maxi").Censor("maxi!"));
    }

    [Fact]
    public void Censor_PlainNumber_IsLeftAlone()
    {
        Assert.Equal("745", CreateCensor("tas").Censor("745"));
    }

    [Fact]
    public void Censor_WordWithLithuanianLetters_DoesNotHideTheWordWithPlainOnes()
    {
        Assert.Equal("sudaryti", CreateCensor("šūd*").Censor("sudaryti"));
    }

    [Fact]
    public void Censor_LithuanianLetters_IgnoresCase()
    {
        Assert.Equal("****** ir ąžuolas", CreateCensor("žiop*").Censor("ŽIOPLY ir ąžuolas"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("*")]
    public void Censor_EmptyListEntry_DoesNotHideEverything(string entry)
    {
        Assert.Equal("good luck", CreateCensor(entry).Censor("good luck"));
    }

    [Fact]
    public void Censor_EmptyList_ChangesNothing()
    {
        Assert.Equal("darn", CreateCensor().Censor("darn"));
    }
}
