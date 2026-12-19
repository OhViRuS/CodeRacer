using CodeRacer.Server.Models;

namespace CodeRacer.Server.Interfaces;

/// <summary>Stores password reset tokens and applies a reset.</summary>
public interface IPasswordResetRepository : IRepository<PasswordResetToken>
{
    /// <summary>Counts the user's tokens that have not expired yet.</summary>
    Task<int> CountActiveAsync(Guid userId, DateTime now, CancellationToken cancellationToken);

    /// <summary>
    /// Adds the token only when the user has fewer than <paramref name="maxActive"/> active tokens,
    /// and returns whether it was added. Counting and adding happen under a lock on the user, so
    /// concurrent requests cannot all pass the check and exceed the limit.
    /// </summary>
    Task<bool> TryAddWithinLimitAsync(
        PasswordResetToken token,
        int maxActive,
        DateTime now,
        CancellationToken cancellationToken);

    /// <summary>Deletes the user's tokens that have expired.</summary>
    Task RemoveExpiredAsync(Guid userId, DateTime now, CancellationToken cancellationToken);

    /// <summary>Deletes the token with the given hash, if it is still there.</summary>
    Task RemoveByHashAsync(string tokenHash, CancellationToken cancellationToken);

    /// <summary>Finds a token by the hash of its value, or returns null.</summary>
    Task<PasswordResetToken?> FindByHashAsync(string tokenHash, CancellationToken cancellationToken);

    /// <summary>
    /// Sets the new password hash and deletes all of the user's tokens, in one save. Returns the
    /// user, or null when the token was already used by another request or the user is gone.
    /// </summary>
    Task<User?> RedeemAsync(PasswordResetToken token, string newPasswordHash, CancellationToken cancellationToken);
}
