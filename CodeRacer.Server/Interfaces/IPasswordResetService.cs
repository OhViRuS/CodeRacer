using CodeRacer.Server.Models;

namespace CodeRacer.Server.Interfaces;

/// <summary>Forgotten password flow: request a reset link, then set a new password with it.</summary>
public interface IPasswordResetService
{
    /// <summary>
    /// Emails a reset link when an account with this address exists. Returns nothing and never
    /// throws for an unknown address, so callers cannot tell whether the address is registered.
    /// </summary>
    Task RequestResetAsync(string email, CancellationToken cancellationToken);

    /// <summary>Sets a new password when <paramref name="token"/> is valid, and uses the token up.</summary>
    Task<PasswordResetResult> ResetPasswordAsync(
        string token,
        string newPassword,
        string confirmPassword,
        CancellationToken cancellationToken);
}
