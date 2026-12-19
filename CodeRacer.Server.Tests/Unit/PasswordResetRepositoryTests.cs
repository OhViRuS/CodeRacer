using CodeRacer.Server.Data;
using CodeRacer.Server.Models;
using CodeRacer.Server.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace CodeRacer.Server.Tests.Unit;

/// <summary>
/// Repository tests for password reset tokens, using the EF Core in-memory database.
/// </summary>
public class PasswordResetRepositoryTests
{
    private static readonly DateTime Now = new(2026, 1, 15, 12, 0, 0, DateTimeKind.Utc);
    private static CancellationToken Cancellation => CancellationToken.None;

    private static CodeRacerDbContext CreateContext(string? databaseName = null, IInterceptor? interceptor = null)
    {
        var builder = new DbContextOptionsBuilder<CodeRacerDbContext>()
            .UseInMemoryDatabase(databaseName ?? Guid.NewGuid().ToString());

        if (interceptor is not null)
        {
            builder.AddInterceptors(interceptor);
        }

        return new CodeRacerDbContext(builder.Options);
    }

    /// <summary>
    /// Plays a second request that is faster: just before the first save of the context under test,
    /// it deletes every token from the shared database, as if it had used them up already.
    /// </summary>
    private sealed class OtherRequestDeletesTokensFirst(string databaseName) : SaveChangesInterceptor
    {
        private bool _done;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (!_done)
            {
                _done = true;
                await using var other = CreateContext(databaseName);
                other.PasswordResetTokens.RemoveRange(await other.PasswordResetTokens.ToListAsync(cancellationToken));
                await other.SaveChangesAsync(cancellationToken);
            }

            return result;
        }
    }

    private static async Task<User> AddUserAsync(CodeRacerDbContext context, string name = "racer")
    {
        var user = new User { UserName = name, Email = name + "@example.com", PasswordHash = "old-hash" };
        context.Users.Add(user);
        await context.SaveChangesAsync();
        return user;
    }

    private static PasswordResetToken Token(Guid userId, string hash, DateTime expiresAt) => new()
    {
        UserId = userId,
        TokenHash = hash,
        CreatedAt = Now.AddMinutes(-10),
        ExpiresAt = expiresAt
    };

    [Fact]
    public async Task CountActiveAsync_CountsOnlyTheUsersUnexpiredTokens()
    {
        // Arrange
        await using var context = CreateContext();
        var user = await AddUserAsync(context);
        var other = await AddUserAsync(context, "other");
        var repository = new PasswordResetRepository(context);
        await repository.AddAsync(Token(user.Id, "a", Now.AddMinutes(10)), Cancellation);
        await repository.AddAsync(Token(user.Id, "b", Now.AddMinutes(20)), Cancellation);
        await repository.AddAsync(Token(user.Id, "expired", Now.AddMinutes(-1)), Cancellation);
        await repository.AddAsync(Token(other.Id, "c", Now.AddMinutes(10)), Cancellation);

        // Act
        var count = await repository.CountActiveAsync(user.Id, Now, Cancellation);

        // Assert
        Assert.Equal(2, count);
    }

    [Fact]
    public async Task RemoveExpiredAsync_RemovesOnlyTheUsersExpiredTokens()
    {
        // Arrange
        await using var context = CreateContext();
        var user = await AddUserAsync(context);
        var other = await AddUserAsync(context, "other");
        var repository = new PasswordResetRepository(context);
        await repository.AddAsync(Token(user.Id, "active", Now.AddMinutes(10)), Cancellation);
        await repository.AddAsync(Token(user.Id, "expired", Now.AddMinutes(-1)), Cancellation);
        await repository.AddAsync(Token(other.Id, "other-expired", Now.AddMinutes(-1)), Cancellation);

        // Act
        await repository.RemoveExpiredAsync(user.Id, Now, Cancellation);

        // Assert
        var remaining = await context.PasswordResetTokens.AsNoTracking().Select(t => t.TokenHash).ToListAsync();
        Assert.Equal(new[] { "active", "other-expired" }, remaining.Order().ToArray());
    }

    [Fact]
    public async Task FindByHashAsync_FindsTheTokenOrReturnsNull()
    {
        // Arrange
        await using var context = CreateContext();
        var user = await AddUserAsync(context);
        var repository = new PasswordResetRepository(context);
        await repository.AddAsync(Token(user.Id, "known-hash", Now.AddMinutes(10)), Cancellation);

        // Act
        var found = await repository.FindByHashAsync("known-hash", Cancellation);
        var missing = await repository.FindByHashAsync("unknown-hash", Cancellation);

        // Assert
        Assert.NotNull(found);
        Assert.Equal(user.Id, found.UserId);
        Assert.Null(missing);
    }

    [Fact]
    public async Task RedeemAsync_ChangesThePasswordAndDeletesAllOfTheUsersTokens()
    {
        // Arrange
        await using var context = CreateContext();
        var user = await AddUserAsync(context);
        var other = await AddUserAsync(context, "other");
        var repository = new PasswordResetRepository(context);
        await repository.AddAsync(Token(user.Id, "used", Now.AddMinutes(10)), Cancellation);
        await repository.AddAsync(Token(user.Id, "second-link", Now.AddMinutes(10)), Cancellation);
        await repository.AddAsync(Token(other.Id, "others-link", Now.AddMinutes(10)), Cancellation);
        var token = await repository.FindByHashAsync("used", Cancellation);

        // Act
        var redeemedUser = await repository.RedeemAsync(token!, "new-hash", Cancellation);

        // Assert
        Assert.NotNull(redeemedUser);
        Assert.Equal(user.Id, redeemedUser.Id);
        Assert.Equal("new-hash", (await context.Users.AsNoTracking().SingleAsync(u => u.Id == user.Id)).PasswordHash);
        Assert.Equal("old-hash", (await context.Users.AsNoTracking().SingleAsync(u => u.Id == other.Id)).PasswordHash);

        var remaining = await context.PasswordResetTokens.AsNoTracking().ToListAsync();
        var onlyRemaining = Assert.Single(remaining);
        Assert.Equal("others-link", onlyRemaining.TokenHash);
        Assert.Null(await repository.FindByHashAsync("used", Cancellation));
    }

    [Fact]
    public async Task RedeemAsync_UserNoLongerExists_ReturnsNullAndChangesNothing()
    {
        // Arrange
        await using var context = CreateContext();
        var repository = new PasswordResetRepository(context);
        var orphan = Token(Guid.NewGuid(), "orphan", Now.AddMinutes(10));

        // Act
        var result = await repository.RedeemAsync(orphan, "new-hash", Cancellation);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public async Task RemoveExpiredAsync_AnotherRequestDeletesTheSameRowsFirst_DoesNotThrow()
    {
        // Arrange - the other request deletes the expired token after this one has loaded it
        var database = Guid.NewGuid().ToString();
        await using var setup = CreateContext(database);
        var user = await AddUserAsync(setup);
        await new PasswordResetRepository(setup).AddAsync(Token(user.Id, "expired", Now.AddMinutes(-1)), Cancellation);
        await using var context = CreateContext(database, new OtherRequestDeletesTokensFirst(database));
        var repository = new PasswordResetRepository(context);

        // Act
        var exception = await Record.ExceptionAsync(() => repository.RemoveExpiredAsync(user.Id, Now, Cancellation));

        // Assert - no error, and the context can still save new tokens afterwards
        Assert.Null(exception);
        await repository.AddAsync(Token(user.Id, "fresh", Now.AddMinutes(10)), Cancellation);
        Assert.Equal(1, await repository.CountActiveAsync(user.Id, Now, Cancellation));
    }

    [Fact]
    public async Task RedeemAsync_BothRequestsLoadedTheToken_AndTheFirstFinishesFirst_TheSecondGetsNull()
    {
        // Arrange - two requests load the same token, as happens while a password is being hashed
        var database = Guid.NewGuid().ToString();
        await using var first = CreateContext(database);
        await using var second = CreateContext(database);
        var user = await AddUserAsync(first);
        var firstRepository = new PasswordResetRepository(first);
        var secondRepository = new PasswordResetRepository(second);
        await firstRepository.AddAsync(Token(user.Id, "shared", Now.AddMinutes(10)), Cancellation);
        var tokenForFirst = await firstRepository.FindByHashAsync("shared", Cancellation);
        var tokenForSecond = await secondRepository.FindByHashAsync("shared", Cancellation);

        // Act - the first request finishes completely before the second one calls RedeemAsync
        var firstResult = await firstRepository.RedeemAsync(tokenForFirst!, "first-hash", Cancellation);
        var secondResult = await secondRepository.RedeemAsync(tokenForSecond!, "second-hash", Cancellation);

        // Assert - the link worked once; the second request is refused although the row is already gone
        Assert.NotNull(firstResult);
        Assert.Null(secondResult);
    }

    [Fact]
    public async Task RedeemAsync_AnotherRequestUsesTheSameTokenFirst_ReturnsNull()
    {
        // Arrange - the other request redeems (deletes) the token after this one has loaded it
        var database = Guid.NewGuid().ToString();
        await using var setup = CreateContext(database);
        var user = await AddUserAsync(setup);
        await new PasswordResetRepository(setup).AddAsync(Token(user.Id, "shared", Now.AddMinutes(10)), Cancellation);
        await using var context = CreateContext(database, new OtherRequestDeletesTokensFirst(database));
        var repository = new PasswordResetRepository(context);
        var token = await repository.FindByHashAsync("shared", Cancellation);

        // Act
        var result = await repository.RedeemAsync(token!, "second-hash", Cancellation);

        // Assert - only one request can win, so the link works exactly once
        Assert.Null(result);
    }

    [Fact]
    public async Task TryAddWithinLimitAsync_BelowTheLimit_AddsTheToken()
    {
        // Arrange
        await using var context = CreateContext();
        var user = await AddUserAsync(context);
        var repository = new PasswordResetRepository(context);

        // Act
        var added = await repository.TryAddWithinLimitAsync(Token(user.Id, "first", Now.AddMinutes(10)), 2, Now, Cancellation);

        // Assert
        Assert.True(added);
        Assert.Equal(1, await repository.CountActiveAsync(user.Id, Now, Cancellation));
    }

    [Fact]
    public async Task TryAddWithinLimitAsync_AtTheLimit_AddsNothing()
    {
        // Arrange - expired tokens and other users' tokens do not count
        await using var context = CreateContext();
        var user = await AddUserAsync(context);
        var other = await AddUserAsync(context, "other");
        var repository = new PasswordResetRepository(context);
        await repository.AddAsync(Token(user.Id, "a", Now.AddMinutes(10)), Cancellation);
        await repository.AddAsync(Token(user.Id, "expired", Now.AddMinutes(-1)), Cancellation);
        await repository.AddAsync(Token(other.Id, "b", Now.AddMinutes(10)), Cancellation);
        await repository.AddAsync(Token(other.Id, "c", Now.AddMinutes(10)), Cancellation);

        // Act
        var second = await repository.TryAddWithinLimitAsync(Token(user.Id, "second", Now.AddMinutes(10)), 2, Now, Cancellation);
        var third = await repository.TryAddWithinLimitAsync(Token(user.Id, "third", Now.AddMinutes(10)), 2, Now, Cancellation);

        // Assert
        Assert.True(second);
        Assert.False(third);
        Assert.Null(await repository.FindByHashAsync("third", Cancellation));
    }

    [Fact]
    public async Task RemoveByHashAsync_DeletesOnlyThatToken_AndIgnoresAMissingOne()
    {
        // Arrange
        await using var context = CreateContext();
        var user = await AddUserAsync(context);
        var repository = new PasswordResetRepository(context);
        await repository.AddAsync(Token(user.Id, "failed-email", Now.AddMinutes(10)), Cancellation);
        await repository.AddAsync(Token(user.Id, "other-link", Now.AddMinutes(10)), Cancellation);

        // Act
        await repository.RemoveByHashAsync("failed-email", Cancellation);
        var exception = await Record.ExceptionAsync(() => repository.RemoveByHashAsync("missing", Cancellation));

        // Assert
        Assert.Null(exception);
        var remaining = Assert.Single(await context.PasswordResetTokens.AsNoTracking().ToListAsync());
        Assert.Equal("other-link", remaining.TokenHash);
    }
}
