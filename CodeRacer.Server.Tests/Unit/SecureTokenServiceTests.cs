using System.Text.RegularExpressions;
using CodeRacer.Server.Services;

namespace CodeRacer.Server.Tests.Unit;

public class SecureTokenServiceTests
{
    private readonly SecureTokenService _service = new();

    [Fact]
    public void GenerateToken_ReturnsUrlSafeTokenOf256Bits()
    {
        // Act
        var token = _service.GenerateToken();

        // Assert - 32 bytes in unpadded base64url is 43 characters
        Assert.Equal(43, token.Length);
        Assert.Matches(new Regex("^[A-Za-z0-9_-]+$"), token);
    }

    [Fact]
    public void GenerateToken_CalledManyTimes_NeverRepeats()
    {
        // Act
        var tokens = Enumerable.Range(0, 200).Select(_ => _service.GenerateToken()).ToList();

        // Assert
        Assert.Equal(tokens.Count, tokens.Distinct().Count());
    }

    [Fact]
    public void ComputeHash_ReturnsLowercaseSha256Hex()
    {
        // Act
        var hash = _service.ComputeHash("abc");

        // Assert - the well-known SHA-256 of "abc"
        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", hash);
    }

    [Fact]
    public void ComputeHash_SameTokenTwice_GivesSameHash_DifferentTokens_GiveDifferentHashes()
    {
        Assert.Equal(_service.ComputeHash("token-a"), _service.ComputeHash("token-a"));
        Assert.NotEqual(_service.ComputeHash("token-a"), _service.ComputeHash("token-b"));
    }

    [Fact]
    public void ComputeHash_IsNotTheToken()
    {
        var token = _service.GenerateToken();

        Assert.NotEqual(token, _service.ComputeHash(token));
    }
}
