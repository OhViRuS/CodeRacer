using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using CodeRacer.Server.Services;
using CodeRacer.Server.Settings;
using CodeRacer.Server.Tests.TestDoubles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace CodeRacer.Server.Tests.Unit;

/// <summary>
/// Unit tests for PasswordResetService: valid, expired, reused and invalid tokens, the same
/// behaviour for unknown emails, and the limit on active links.
/// </summary>
public class PasswordResetServiceTests
{
    private const string RawToken = "raw-token-value";
    private const string TokenHash = "hash-of-raw-token-value";

    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly IPasswordResetRepository _tokens = Substitute.For<IPasswordResetRepository>();
    private readonly IAuthenticationService _authentication = Substitute.For<IAuthenticationService>();
    private readonly ISecureTokenService _tokenService = Substitute.For<ISecureTokenService>();
    private readonly RecordingEmailQueue _emails = new();
    private readonly FixedTimeProvider _clock = new();
    private readonly PasswordResetOptions _options = new() { PublicBaseUrl = "https://coderacer.example/" };
    private readonly PasswordResetService _service;

    private static CancellationToken Cancellation => CancellationToken.None;

    private static DateTime Now => FixedTimeProvider.DefaultNow.UtcDateTime;

    private readonly User _user = new()
    {
        Id = Guid.NewGuid(),
        UserName = "racer",
        Email = "racer@example.com",
        PasswordHash = "old-hash"
    };

    public PasswordResetServiceTests()
    {
        _tokenService.GenerateToken().Returns(RawToken);
        _tokenService.ComputeHash(RawToken).Returns(TokenHash);
        _authentication.HashPassword(Arg.Any<string>()).Returns(call => "hashed:" + call.Arg<string>());
        _tokens.TryAddWithinLimitAsync(
                Arg.Any<PasswordResetToken>(), Arg.Any<int>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(true);

        _service = new PasswordResetService(
            _users,
            _tokens,
            _authentication,
            _tokenService,
            new PasswordResetNotifier(_emails, Options.Create(_options), Substitute.For<IServiceScopeFactory>()),
            Options.Create(_options),
            _clock,
            NullLogger<PasswordResetService>.Instance);
    }

    private PasswordResetToken ValidStoredToken(DateTime? expiresAt = null) => new()
    {
        UserId = _user.Id,
        TokenHash = TokenHash,
        CreatedAt = Now.AddMinutes(-5),
        ExpiresAt = expiresAt ?? Now.AddMinutes(25)
    };

    #region RequestResetAsync

    [Fact]
    public async Task RequestResetAsync_KnownEmail_StoresOnlyTheHashAndEmailsTheLink()
    {
        // Arrange
        _users.FindByEmailAsync("racer@example.com", Cancellation).Returns(_user);

        // Act
        await _service.RequestResetAsync("racer@example.com", Cancellation);

        // Assert - the stored row holds the hash, never the token, and expires after 30 minutes
        await _tokens.Received(1).TryAddWithinLimitAsync(
            Arg.Is<PasswordResetToken>(token =>
                token.UserId == _user.Id
                && token.TokenHash == TokenHash
                && token.CreatedAt == Now
                && token.ExpiresAt == Now.AddMinutes(30)),
            _options.MaxActiveTokensPerUser,
            Now,
            Cancellation);

        var email = Assert.Single(_emails.Messages);
        Assert.Equal("racer@example.com", email.To);
        Assert.Contains($"https://coderacer.example/?reset={RawToken}", email.Body);
        Assert.DoesNotContain(TokenHash, email.Body);
        Assert.Contains("30 minutes", email.Body);
    }

    [Fact]
    public async Task RequestResetAsync_EmailWithSpacesAndCapitals_IsLookedUpTrimmed()
    {
        // Arrange
        _users.FindByEmailAsync("Racer@Example.com", Cancellation).Returns(_user);

        // Act
        await _service.RequestResetAsync("  Racer@Example.com  ", Cancellation);

        // Assert
        Assert.Single(_emails.Messages);
    }

    [Fact]
    public async Task RequestResetAsync_UnknownEmail_StoresNothingAndSendsNothing()
    {
        // Arrange
        _users.FindByEmailAsync("nobody@example.com", Cancellation).Returns((User?)null);

        // Act
        await _service.RequestResetAsync("nobody@example.com", Cancellation);

        // Assert
        await _tokens.DidNotReceiveWithAnyArgs().TryAddWithinLimitAsync(default!, default, default, default);
        Assert.Empty(_emails.Messages);
    }

    [Fact]
    public async Task RequestResetAsync_GuestAccount_StoresNothingAndSendsNothing()
    {
        // Arrange
        var guest = new User { Id = GuestAccount.Id, UserName = GuestAccount.UserName, Email = GuestAccount.Email };
        _users.FindByEmailAsync(GuestAccount.Email, Cancellation).Returns(guest);

        // Act
        await _service.RequestResetAsync(GuestAccount.Email, Cancellation);

        // Assert
        await _tokens.DidNotReceiveWithAnyArgs().TryAddWithinLimitAsync(default!, default, default, default);
        Assert.Empty(_emails.Messages);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task RequestResetAsync_BlankEmail_DoesNothing(string email)
    {
        // Act
        await _service.RequestResetAsync(email, Cancellation);

        // Assert
        await _users.DidNotReceiveWithAnyArgs().FindByEmailAsync(default!, default);
        Assert.Empty(_emails.Messages);
    }

    [Fact]
    public async Task RequestResetAsync_AlreadyAtTheLimitOfActiveLinks_SendsNothing()
    {
        // Arrange
        _users.FindByEmailAsync("racer@example.com", Cancellation).Returns(_user);
        _tokens.TryAddWithinLimitAsync(
                Arg.Any<PasswordResetToken>(), Arg.Any<int>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(false);

        // Act
        await _service.RequestResetAsync("racer@example.com", Cancellation);

        // Assert - the repository refused the token, so no email goes out
        Assert.Empty(_emails.Messages);
    }

    [Fact]
    public async Task RequestResetAsync_RemovesTheUsersExpiredTokensFirst()
    {
        // Arrange
        _users.FindByEmailAsync("racer@example.com", Cancellation).Returns(_user);

        // Act
        await _service.RequestResetAsync("racer@example.com", Cancellation);

        // Assert
        await _tokens.Received(1).RemoveExpiredAsync(_user.Id, Now, Cancellation);
    }

    #endregion

    #region ResetPasswordAsync

    [Fact]
    public async Task ResetPasswordAsync_ValidToken_ChangesPasswordAndNotifiesTheUser()
    {
        // Arrange
        var stored = ValidStoredToken();
        _tokens.FindByHashAsync(TokenHash, Cancellation).Returns(stored);
        _tokens.RedeemAsync(stored, "hashed:NewPassword123", Cancellation).Returns(_user);

        // Act
        var result = await _service.ResetPasswordAsync(RawToken, "NewPassword123", "NewPassword123", Cancellation);

        // Assert
        Assert.Equal(PasswordResetResult.Succeeded, result);
        await _tokens.Received(1).RedeemAsync(stored, "hashed:NewPassword123", Cancellation);
        var email = Assert.Single(_emails.Messages);
        Assert.Equal("racer@example.com", email.To);
        Assert.Contains("was just changed", email.Body);
    }

    [Fact]
    public async Task ResetPasswordAsync_UnknownToken_IsInvalid()
    {
        // Arrange
        _tokens.FindByHashAsync(TokenHash, Cancellation).Returns((PasswordResetToken?)null);

        // Act
        var result = await _service.ResetPasswordAsync(RawToken, "NewPassword123", "NewPassword123", Cancellation);

        // Assert
        Assert.Equal(PasswordResetResult.InvalidToken, result);
        await _tokens.DidNotReceiveWithAnyArgs().RedeemAsync(default!, default!, default);
        Assert.Empty(_emails.Messages);
    }

    [Fact]
    public async Task ResetPasswordAsync_ExpiredToken_IsInvalid()
    {
        // Arrange
        _tokens.FindByHashAsync(TokenHash, Cancellation).Returns(ValidStoredToken(expiresAt: Now.AddSeconds(-1)));

        // Act
        var result = await _service.ResetPasswordAsync(RawToken, "NewPassword123", "NewPassword123", Cancellation);

        // Assert
        Assert.Equal(PasswordResetResult.InvalidToken, result);
        await _tokens.DidNotReceiveWithAnyArgs().RedeemAsync(default!, default!, default);
    }

    [Fact]
    public async Task ResetPasswordAsync_TokenExpiringRightNow_IsInvalid()
    {
        // Arrange
        _tokens.FindByHashAsync(TokenHash, Cancellation).Returns(ValidStoredToken(expiresAt: Now));

        // Act
        var result = await _service.ResetPasswordAsync(RawToken, "NewPassword123", "NewPassword123", Cancellation);

        // Assert
        Assert.Equal(PasswordResetResult.InvalidToken, result);
    }

    [Fact]
    public async Task ResetPasswordAsync_TokenUsedByAnotherRequestFirst_IsInvalid()
    {
        // Arrange - the token was found, but the repository reports it was used up in the meantime
        var stored = ValidStoredToken();
        _tokens.FindByHashAsync(TokenHash, Cancellation).Returns(stored);
        _tokens.RedeemAsync(stored, Arg.Any<string>(), Cancellation).Returns((User?)null);

        // Act
        var result = await _service.ResetPasswordAsync(RawToken, "NewPassword123", "NewPassword123", Cancellation);

        // Assert
        Assert.Equal(PasswordResetResult.InvalidToken, result);
        Assert.Empty(_emails.Messages);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ResetPasswordAsync_BlankToken_IsInvalidWithoutLookup(string token)
    {
        // Act
        var result = await _service.ResetPasswordAsync(token, "NewPassword123", "NewPassword123", Cancellation);

        // Assert
        Assert.Equal(PasswordResetResult.InvalidToken, result);
        await _tokens.DidNotReceiveWithAnyArgs().FindByHashAsync(default!, default);
    }

    [Theory]
    [InlineData("short", "short")]
    [InlineData("NewPassword123", "DifferentPassword123")]
    [InlineData("", "")]
    [InlineData("        ", "        ")]
    public async Task ResetPasswordAsync_UnacceptablePassword_IsInvalidPasswordAndKeepsTheToken(
        string password,
        string confirmation)
    {
        // Arrange
        _tokens.FindByHashAsync(TokenHash, Cancellation).Returns(ValidStoredToken());

        // Act
        var result = await _service.ResetPasswordAsync(RawToken, password, confirmation, Cancellation);

        // Assert - a typo must not use the link up
        Assert.Equal(PasswordResetResult.InvalidPassword, result);
        await _tokens.DidNotReceiveWithAnyArgs().RedeemAsync(default!, default!, default);
    }

    [Fact]
    public async Task ResetPasswordAsync_LooksTheTokenUpByHash_NotByValue()
    {
        // Arrange
        _tokens.FindByHashAsync(Arg.Any<string>(), Cancellation).Returns((PasswordResetToken?)null);

        // Act
        await _service.ResetPasswordAsync(RawToken, "NewPassword123", "NewPassword123", Cancellation);

        // Assert
        await _tokens.Received(1).FindByHashAsync(TokenHash, Cancellation);
        await _tokens.DidNotReceive().FindByHashAsync(RawToken, Arg.Any<CancellationToken>());
    }

    #endregion
}
