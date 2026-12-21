using System.Security.Claims;
using CodeRacer.Server.Exceptions;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using CodeRacer.Server.Models.Multiplayer;
using CodeRacer.Server.Services;
using NSubstitute;

namespace CodeRacer.Server.Tests.Unit;

public class PlayerIdentityResolverTests
{
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly PlayerIdentityResolver _resolver;

    public PlayerIdentityResolverTests()
    {
        _resolver = new PlayerIdentityResolver(_userRepository);
    }

    [Fact]
    public async Task ResolveAsync_Guest_UsesTheTrimmedNameWithoutAnAccount()
    {
        var identity = await _resolver.ResolveAsync(null, "  Alice  ", CancellationToken.None);

        Assert.Equal(new PlayerIdentity("Alice", null), identity);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(GuestAccount.UserName)]
    public async Task ResolveAsync_GuestWithoutAUsableName_PlaysAsGuest(string? requestedName)
    {
        var identity = await _resolver.ResolveAsync(null, requestedName, CancellationToken.None);

        Assert.Equal(GuestAccount.UserName, identity.UserName);
        await _userRepository.DidNotReceiveWithAnyArgs().UserNameExistsAsync(default!, default);
    }

    [Fact]
    public async Task ResolveAsync_GuestNameLongerThanTheLimit_IsRejected()
    {
        var name = new string('a', PlayerIdentityResolver.MaxUserNameLength + 1);

        var exception = await Assert.ThrowsAsync<PlayerNameRejectedException>(
            () => _resolver.ResolveAsync(null, name, CancellationToken.None));

        Assert.Equal($"User name must be at most {PlayerIdentityResolver.MaxUserNameLength} characters.", exception.Message);
    }

    [Fact]
    public async Task ResolveAsync_GuestUsingARegisteredName_IsRejected()
    {
        _userRepository.UserNameExistsAsync("Alice", Arg.Any<CancellationToken>()).Returns(true);

        var exception = await Assert.ThrowsAsync<PlayerNameRejectedException>(
            () => _resolver.ResolveAsync(null, "Alice", CancellationToken.None));

        Assert.Equal("User name 'Alice' belongs to a registered user. Please sign in to use it.", exception.Message);
    }

    // The token decides who a signed-in player is, so a name sent by the client cannot change it.
    [Fact]
    public async Task ResolveAsync_SignedIn_UsesTheNameAndIdFromTheToken()
    {
        var userId = Guid.NewGuid();

        var identity = await _resolver.ResolveAsync(SignedIn("RealAlice", userId), "FakeBob", CancellationToken.None);

        Assert.Equal(new PlayerIdentity("RealAlice", userId), identity);
        await _userRepository.DidNotReceiveWithAnyArgs().UserNameExistsAsync(default!, default);
    }

    [Fact]
    public async Task ResolveAsync_SignedInAsTheSharedGuestAccount_HasNoAccountId()
    {
        var identity = await _resolver.ResolveAsync(SignedIn("Someone", GuestAccount.Id), null, CancellationToken.None);

        Assert.Null(identity.UserId);
    }

    [Fact]
    public async Task ResolveAsync_TokenWithoutAName_FallsBackToTheRequestedName()
    {
        var userId = Guid.NewGuid();
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, userId.ToString())],
            "TestAuth"));

        var identity = await _resolver.ResolveAsync(principal, "Bob", CancellationToken.None);

        Assert.Equal(new PlayerIdentity("Bob", userId), identity);
    }

    private static ClaimsPrincipal SignedIn(string userName, Guid userId) =>
        new(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(ClaimTypes.Name, userName)
            ],
            "TestAuth"));
}
