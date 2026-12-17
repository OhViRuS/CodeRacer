using CodeRacer.Server.Services;

namespace CodeRacer.Server.Tests.Unit;

public class RandomLobbyIdGeneratorTests
{
    private readonly RandomLobbyIdGenerator _generator = new();

    [Fact]
    public void Generate_ReturnsACodeOfTheFixedLength()
    {
        Assert.Equal(RandomLobbyIdGenerator.LobbyIdLength, _generator.Generate().Length);
    }

    [Fact]
    public void Generate_OnlyUsesCharactersThatAreHardToConfuse()
    {
        var codes = Enumerable.Range(0, 200).Select(_ => _generator.Generate());

        Assert.All(codes, code => Assert.All(code, character =>
            Assert.Contains(character, RandomLobbyIdGenerator.IdCharacters)));
        Assert.DoesNotContain('O', RandomLobbyIdGenerator.IdCharacters);
        Assert.DoesNotContain('0', RandomLobbyIdGenerator.IdCharacters);
        Assert.DoesNotContain('I', RandomLobbyIdGenerator.IdCharacters);
        Assert.DoesNotContain('1', RandomLobbyIdGenerator.IdCharacters);
    }

    [Fact]
    public void Generate_ReturnsDifferentCodes()
    {
        // 32^6 possible codes, so 100 draws repeating more than once would point to a broken source.
        var codes = Enumerable.Range(0, 100).Select(_ => _generator.Generate()).ToHashSet();

        Assert.True(codes.Count >= 99);
    }
}
