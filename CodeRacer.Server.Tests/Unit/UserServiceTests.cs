using CodeRacer.Server.Dtos;
using CodeRacer.Server.Exceptions;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using CodeRacer.Server.Services;
using CodeRacer.Server.Tests.TestDoubles;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace CodeRacer.Server.Tests.Unit;

/// <summary>
/// Unit tests for UserService.
/// Uses NSubstitute to mock IUserRepository and IAuthenticationService dependencies,
/// and a fixed clock so timestamps can be asserted exactly.
/// </summary>
public class UserServiceTests
{
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IAuthenticationService _authenticationService = Substitute.For<IAuthenticationService>();
    private readonly FixedTimeProvider _clock = new();
    private readonly IUserService _userService;

    private static CancellationToken Cancellation => CancellationToken.None;

    public UserServiceTests()
    {
        _userService = new UserService(_userRepository, _authenticationService, _clock);
    }

    private static AuthenticationToken Token => new("token123", FixedTimeProvider.DefaultNow.UtcDateTime.AddHours(1));

    #region Registration Tests

    [Fact]
    public async Task RegisterAsync_ValidRequest_CreatesUserAndReturnsAuthenticationResponse()
    {
        // Arrange
        var request = new RegisterUserRequest("testuser", "test@example.com", "ValidPass123", "ValidPass123");
        var createdUser = new User
        {
            Id = Guid.NewGuid(),
            UserName = request.UserName,
            Email = request.Email,
            PasswordHash = "hashed_password",
            CreatedAt = DateTime.UtcNow
        };

        _userRepository.UserNameExistsAsync(request.UserName, Cancellation).Returns(false);
        _userRepository.EmailExistsAsync(request.Email, Cancellation).Returns(false);
        _userRepository.AddAsync(Arg.Any<User>(), Cancellation).Returns(createdUser);
        _authenticationService.HashPassword(request.Password).Returns("hashed_password");
        _authenticationService.GenerateToken(createdUser.Id, createdUser.UserName).Returns(Token);

        // Act
        var result = await _userService.RegisterAsync(request, Cancellation);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("token123", result.Token);
        Assert.Equal(createdUser.Id, result.User.Id);
        Assert.Equal(request.UserName, result.User.UserName);
        Assert.Equal(request.Email, result.User.Email);
        Assert.Equal(Token.ExpiresAt, result.ExpiresAt);
        await _userRepository.Received(1).AddAsync(Arg.Any<User>(), Cancellation);
    }

    [Fact]
    public async Task RegisterAsync_ValidRequest_StampsCreatedAtFromClock()
    {
        // Arrange
        var request = new RegisterUserRequest("testuser", "test@example.com", "ValidPass123", "ValidPass123");
        _userRepository.AddAsync(Arg.Any<User>(), Cancellation).Returns(call => call.Arg<User>());
        _authenticationService.GenerateToken(Arg.Any<Guid>(), Arg.Any<string>()).Returns(Token);

        // Act
        await _userService.RegisterAsync(request, Cancellation);

        // Assert
        await _userRepository.Received(1).AddAsync(
            Arg.Is<User>(u => u.CreatedAt == FixedTimeProvider.DefaultNow.UtcDateTime),
            Cancellation);
    }

    [Fact]
    public async Task RegisterAsync_DuplicateDetectedOnInsert_ReturnsNull()
    {
        // Arrange - the existence checks pass, but another request wins the race to insert
        var request = new RegisterUserRequest("racer", "racer@example.com", "ValidPass123", "ValidPass123");
        _userRepository.AddAsync(Arg.Any<User>(), Cancellation)
            .ThrowsAsync(new DuplicateUserException(new Exception("unique index")));

        // Act
        var result = await _userService.RegisterAsync(request, Cancellation);

        // Assert
        Assert.Null(result);
        _authenticationService.DidNotReceiveWithAnyArgs().GenerateToken(default, default!);
    }

    [Fact]
    public async Task RegisterAsync_CancelledToken_ThrowsAndDoesNoWork()
    {
        // Arrange
        var request = new RegisterUserRequest("testuser", "test@example.com", "ValidPass123", "ValidPass123");
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act & Assert
        await Assert.ThrowsAsync<OperationCanceledException>(() => _userService.RegisterAsync(request, cts.Token));
        Assert.Empty(_userRepository.ReceivedCalls());
        Assert.Empty(_authenticationService.ReceivedCalls());
    }

    [Fact]
    public async Task RegisterAsync_UserNameAlreadyExists_ReturnsNull()
    {
        // Arrange
        var request = new RegisterUserRequest("existing", "new@example.com", "ValidPass123", "ValidPass123");
        _userRepository.UserNameExistsAsync(request.UserName, Cancellation).Returns(true);

        // Act
        var result = await _userService.RegisterAsync(request, Cancellation);

        // Assert
        Assert.Null(result);
        await _userRepository.DidNotReceive().AddAsync(Arg.Any<User>(), Cancellation);
    }

    [Fact]
    public async Task RegisterAsync_EmailAlreadyExists_ReturnsNull()
    {
        // Arrange
        var request = new RegisterUserRequest("newuser", "existing@example.com", "ValidPass123", "ValidPass123");
        _userRepository.UserNameExistsAsync(request.UserName, Cancellation).Returns(false);
        _userRepository.EmailExistsAsync(request.Email, Cancellation).Returns(true);

        // Act
        var result = await _userService.RegisterAsync(request, Cancellation);

        // Assert
        Assert.Null(result);
        await _userRepository.DidNotReceive().AddAsync(Arg.Any<User>(), Cancellation);
    }

    [Theory]
    [InlineData("", "test@example.com", "Password123", "Password123")] // Empty username
    [InlineData("testuser", "", "Password123", "Password123")] // Empty email
    [InlineData("testuser", "test@example.com", "", "")] // Empty password
    [InlineData("testuser", "test@example.com", "Pass123", "DifferentPass")]  // Password mismatch
    [InlineData("testuser", "test@example.com", "short", "short")] // Password too short
    public async Task RegisterAsync_InvalidRequest_ReturnsNull(string username, string email, string password, string confirmPassword)
    {
        // Arrange
        var request = new RegisterUserRequest(username, email, password, confirmPassword);

        // Act
        var result = await _userService.RegisterAsync(request, Cancellation);

        // Assert
        Assert.Null(result);
    }

    [Theory]
    [InlineData("guest@coderacer.local")]
    [InlineData(" GUEST@CodeRacer.Local ")]
    public async Task RegisterAsync_ReservedGuestEmail_ReturnsNullWithoutSaving(string email)
    {
        // Arrange - a real account holding this email would stop the guest account from being created
        var request = new RegisterUserRequest("someone", email, "ValidPass123", "ValidPass123");

        // Act
        var result = await _userService.RegisterAsync(request, Cancellation);

        // Assert
        Assert.Null(result);
        Assert.Empty(_userRepository.ReceivedCalls());
    }

    [Fact]
    public async Task RegisterAsync_UserNameContainsAt_ReturnsNullWithoutSaving()
    {
        // Arrange - such a username could shadow another account's email at login
        var request = new RegisterUserRequest("alice@example.com", "mallory@example.com", "ValidPass123", "ValidPass123");

        // Act
        var result = await _userService.RegisterAsync(request, Cancellation);

        // Assert
        Assert.Null(result);
        Assert.Empty(_userRepository.ReceivedCalls());
    }

    [Theory]
    [InlineData("Guest")]
    [InlineData("guest")]
    [InlineData(" GUEST ")]
    public async Task RegisterAsync_ReservedGuestName_ReturnsNullWithoutSaving(string userName)
    {
        // Arrange
        var request = new RegisterUserRequest(userName, "someone@example.com", "ValidPass123", "ValidPass123");

        // Act
        var result = await _userService.RegisterAsync(request, Cancellation);

        // Assert
        Assert.Null(result);
        Assert.Empty(_userRepository.ReceivedCalls());
    }

    #endregion

    #region Login Tests

    [Fact]
    public async Task LoginAsync_IdentifierWithAt_LooksUpEmailFirst()
    {
        // Arrange
        var request = new LoginRequest("alice@example.com", "password123");
        var alice = new User { Id = Guid.NewGuid(), UserName = "alice", Email = "alice@example.com", PasswordHash = "hash" };
        _userRepository.FindByEmailAsync(request.UserNameOrEmail, Cancellation).Returns(alice);
        _authenticationService.VerifyPassword(request.Password, alice.PasswordHash).Returns(true);
        _authenticationService.GenerateToken(alice.Id, alice.UserName).Returns(Token);

        // Act
        var result = await _userService.LoginAsync(request, Cancellation);

        // Assert
        Assert.Equal(alice.Id, result!.User.Id);
        await _userRepository.DidNotReceiveWithAnyArgs().FindByUserNameAsync(default!, default);
    }

    [Fact]
    public async Task LoginAsync_UnknownUser_StillSpendsPasswordCheckTime()
    {
        // Arrange
        var request = new LoginRequest("nobody", "password123");
        _userRepository.FindByUserNameAsync(request.UserNameOrEmail, Cancellation).Returns((User?)null);
        _userRepository.FindByEmailAsync(request.UserNameOrEmail, Cancellation).Returns((User?)null);

        // Act
        var result = await _userService.LoginAsync(request, Cancellation);

        // Assert - same bcrypt cost as a wrong password, so timing doesn't reveal unknown accounts
        Assert.Null(result);
        _authenticationService.Received(1).SimulatePasswordCheck(request.Password);
    }

    [Fact]
    public async Task LoginAsync_GuestAccount_ReturnsNull()
    {
        // Arrange
        var guest = new User
        {
            Id = GuestAccount.Id,
            UserName = GuestAccount.UserName,
            Email = GuestAccount.Email,
            PasswordHash = GuestAccount.PasswordHash
        };
        _userRepository.FindByUserNameAsync(GuestAccount.UserName, Cancellation).Returns(guest);
        _authenticationService.VerifyPassword(Arg.Any<string>(), Arg.Any<string>()).Returns(true);

        // Act
        var result = await _userService.LoginAsync(new LoginRequest(GuestAccount.UserName, "anything"), Cancellation);

        // Assert - refused even if the password check were somehow to pass
        Assert.Null(result);
        _authenticationService.DidNotReceiveWithAnyArgs().GenerateToken(default, default!);
    }

    [Fact]
    public async Task LoginAsync_CorrectCredentialsByUsername_ReturnsAuthenticationResponse()
    {
        // Arrange
        var request = new LoginRequest("testuser", "password123");
        var user = new User
        {
            Id = Guid.NewGuid(),
            UserName = "testuser",
            Email = "test@example.com",
            PasswordHash = "hashed_password",
            CreatedAt = DateTime.UtcNow
        };

        _userRepository.FindByUserNameAsync(request.UserNameOrEmail, Cancellation).Returns(user);
        _authenticationService.VerifyPassword(request.Password, user.PasswordHash).Returns(true);
        _authenticationService.GenerateToken(user.Id, user.UserName).Returns(Token);

        // Act
        var result = await _userService.LoginAsync(request, Cancellation);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("token123", result.Token);
        Assert.Equal(user.Id, result.User.Id);
        Assert.Equal(user.UserName, result.User.UserName);
    }

    [Fact]
    public async Task LoginAsync_CorrectCredentialsByEmail_ReturnsAuthenticationResponse()
    {
        // Arrange
        var request = new LoginRequest("test@example.com", "password123");
        var user = new User
        {
            Id = Guid.NewGuid(),
            UserName = "testuser",
            Email = "test@example.com",
            PasswordHash = "hashed_password",
            CreatedAt = DateTime.UtcNow
        };

        _userRepository.FindByUserNameAsync(request.UserNameOrEmail, Cancellation).Returns((User?)null);
        _userRepository.FindByEmailAsync(request.UserNameOrEmail, Cancellation).Returns(user);
        _authenticationService.VerifyPassword(request.Password, user.PasswordHash).Returns(true);
        _authenticationService.GenerateToken(user.Id, user.UserName).Returns(Token);

        // Act
        var result = await _userService.LoginAsync(request, Cancellation);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("token123", result.Token);
    }

    [Fact]
    public async Task LoginAsync_IncorrectPassword_ReturnsNull()
    {
        // Arrange
        var request = new LoginRequest("testuser", "wrongpassword");
        var user = new User
        {
            Id = Guid.NewGuid(),
            UserName = "testuser",
            Email = "test@example.com",
            PasswordHash = "hashed_password"
        };

        _userRepository.FindByUserNameAsync(request.UserNameOrEmail, Cancellation).Returns(user);
        _authenticationService.VerifyPassword(request.Password, user.PasswordHash).Returns(false);

        // Act
        var result = await _userService.LoginAsync(request, Cancellation);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task LoginAsync_UserNotFound_ReturnsNull()
    {
        // Arrange
        var request = new LoginRequest("nonexistent", "password123");
        _userRepository.FindByUserNameAsync(request.UserNameOrEmail, Cancellation).Returns((User?)null);
        _userRepository.FindByEmailAsync(request.UserNameOrEmail, Cancellation).Returns((User?)null);

        // Act
        var result = await _userService.LoginAsync(request, Cancellation);

        // Assert
        Assert.Null(result);
    }

    #endregion

    #region Profile Tests

    [Fact]
    public async Task GetOwnProfileAsync_UserExists_ReturnsUserDtoWithEmail()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var user = new User { Id = userId, UserName = "testuser", Email = "test@example.com", CreatedAt = DateTime.UtcNow };
        _userRepository.GetByIdAsync(userId, Cancellation).Returns(user);

        // Act
        var result = await _userService.GetOwnProfileAsync(userId, Cancellation);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(userId, result.Id);
        Assert.Equal("testuser", result.UserName);
        Assert.Equal("test@example.com", result.Email);
    }

    [Fact]
    public async Task GetOwnProfileAsync_UserNotFound_ReturnsNull()
    {
        // Arrange
        var userId = Guid.NewGuid();
        _userRepository.GetByIdAsync(userId, Cancellation).Returns((User?)null);

        // Act
        var result = await _userService.GetOwnProfileAsync(userId, Cancellation);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task GetPublicProfileAsync_UserExists_ReturnsProfileWithoutEmail()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var createdAt = FixedTimeProvider.DefaultNow.UtcDateTime;
        var user = new User { Id = userId, UserName = "testuser", Email = "test@example.com", CreatedAt = createdAt };
        _userRepository.GetByIdAsync(userId, Cancellation).Returns(user);

        // Act
        var result = await _userService.GetPublicProfileAsync(userId, Cancellation);

        // Assert
        Assert.Equal(new PublicUserDto(userId, "testuser", createdAt), result);
    }

    [Fact]
    public async Task GetPublicProfileAsync_UserNotFound_ReturnsNull()
    {
        // Arrange
        var userId = Guid.NewGuid();
        _userRepository.GetByIdAsync(userId, Cancellation).Returns((User?)null);

        // Act
        var result = await _userService.GetPublicProfileAsync(userId, Cancellation);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task SearchPublicProfilesAsync_BlankQuery_ReturnsEmptyWithoutQueryingRepository()
    {
        // Act
        var result = await _userService.SearchPublicProfilesAsync("   ", 10, Cancellation);

        // Assert
        Assert.Empty(result);
        Assert.Empty(_userRepository.ReceivedCalls());
    }

    [Fact]
    public async Task SearchPublicProfilesAsync_OversizedQuery_ReturnsEmptyWithoutQueryingRepository()
    {
        // Act
        var result = await _userService.SearchPublicProfilesAsync(new string('a', 51), 10, Cancellation);

        // Assert
        Assert.Empty(result);
        Assert.Empty(_userRepository.ReceivedCalls());
    }

    [Fact]
    public async Task SearchPublicProfilesAsync_MapsMatchesAndClampsLimit()
    {
        // Arrange
        var createdAt = FixedTimeProvider.DefaultNow.UtcDateTime;
        var alice = new User { Id = Guid.NewGuid(), UserName = "alice", Email = "alice@example.com", CreatedAt = createdAt };
        _userRepository.SearchByUserNameAsync("ali", 20, Cancellation).Returns([alice]);

        // Act
        var result = await _userService.SearchPublicProfilesAsync("ali", 100, Cancellation);

        // Assert
        Assert.Equal([new PublicUserDto(alice.Id, "alice", createdAt)], result);
        await _userRepository.Received(1).SearchByUserNameAsync("ali", 20, Cancellation);
    }

    #endregion
}
