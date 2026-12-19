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

    public async Task RemoveExpiredAsync(Guid userId, DateTime now, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var expired = await DbSet
            .Where(token => token.UserId == userId && token.ExpiresAt <= now)
            .ToListAsync(cancellationToken);

        if (expired.Count == 0)
        {
            return;
        }

        DbSet.RemoveRange(expired);
        await Context.SaveChangesAsync(cancellationToken);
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
        DbSet.RemoveRange(userTokens);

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
