using CodeRacer.Server.Data;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace CodeRacer.Server.Repositories;

/// <summary>
/// Password reset token storage. Using a token deletes its row, and deleting a row that another
/// request has already deleted fails, so a token can be used only once even when two requests
/// arrive at the same time.
/// </summary>
public class PasswordResetRepository(CodeRacerDbContext context)
    : Repository<PasswordResetToken>(context), IPasswordResetRepository
{
    public async Task<int> CountActiveAsync(Guid userId, DateTime now, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await DbSet
            .AsNoTracking()
            .CountAsync(token => token.UserId == userId && token.ExpiresAt > now, cancellationToken);
    }

    public async Task<bool> TryAddWithinLimitAsync(
        PasswordResetToken token,
        int maxActive,
        DateTime now,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!Context.Database.IsRelational())
        {
            // The in-memory provider (tests without Docker) has no transactions or row locks.
            return await AddIfBelowLimitAsync(token, maxActive, now, cancellationToken);
        }

        await using var transaction = await Context.Database.BeginTransactionAsync(cancellationToken);

        // Locks the user's row until the commit. Concurrent requests for the same user wait here, so
        // each one counts after the previous one has saved its token (a plain count followed by an
        // insert would let all of them pass the check).
        await Context.Database.ExecuteSqlInterpolatedAsync(
            $"""SELECT "Id" FROM "Users" WHERE "Id" = {token.UserId} FOR UPDATE""",
            cancellationToken);

        var added = await AddIfBelowLimitAsync(token, maxActive, now, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return added;
    }

    private async Task<bool> AddIfBelowLimitAsync(
        PasswordResetToken token,
        int maxActive,
        DateTime now,
        CancellationToken cancellationToken)
    {
        if (await CountActiveAsync(token.UserId, now, cancellationToken) >= maxActive)
        {
            return false;
        }

        await AddAsync(token, cancellationToken);
        return true;
    }

    public async Task RemoveExpiredAsync(Guid userId, DateTime now, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var expired = await DbSet
            .Where(token => token.UserId == userId && token.ExpiresAt <= now)
            .ToListAsync(cancellationToken);

        await DeleteIgnoringMissingAsync(expired, cancellationToken);
    }

    public async Task RemoveByHashAsync(string tokenHash, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var tokens = await DbSet.Where(token => token.TokenHash == tokenHash).ToListAsync(cancellationToken);

        await DeleteIgnoringMissingAsync(tokens, cancellationToken);
    }

    /// <summary>
    /// Deletes the tokens. A parallel request may have deleted some of them already, which is what
    /// was wanted anyway, so that is not an error; the tokens are detached so a later save does not
    /// try to delete them again.
    /// </summary>
    private async Task DeleteIgnoringMissingAsync(List<PasswordResetToken> tokens, CancellationToken cancellationToken)
    {
        if (tokens.Count == 0)
        {
            return;
        }

        DbSet.RemoveRange(tokens);

        try
        {
            await Context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            foreach (var token in tokens)
            {
                Context.Entry(token).State = EntityState.Detached;
            }
        }
    }

    public async Task<PasswordResetToken?> FindByHashAsync(string tokenHash, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Tracked on purpose: RedeemAsync deletes it, which is what makes the token single-use.
        return await DbSet.FirstOrDefaultAsync(token => token.TokenHash == tokenHash, cancellationToken);
    }

    public async Task<User?> RedeemAsync(
        PasswordResetToken token,
        string newPasswordHash,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await Context.Set<User>().FindAsync(new object[] { token.UserId }, cancellationToken);
        if (user == null)
        {
            return null;
        }

        user.PasswordHash = newPasswordHash;

        // Every other link of this user stops working too, now that the password has changed.
        var userTokens = await DbSet.Where(t => t.UserId == token.UserId).ToListAsync(cancellationToken);

        // The given token is always deleted too. If another request used it in the meantime, its row is
        // gone and the query above no longer returns it; deleting the token that was loaded earlier makes
        // the save fail, so the link cannot be used twice.
        DbSet.RemoveRange(userTokens.Append(token).DistinctBy(t => t.Id));

        try
        {
            await Context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another request used this token first: its row is already deleted.
            foreach (var entry in Context.ChangeTracker.Entries().ToList())
            {
                entry.State = EntityState.Detached;
            }

            return null;
        }

        return user;
    }
}
