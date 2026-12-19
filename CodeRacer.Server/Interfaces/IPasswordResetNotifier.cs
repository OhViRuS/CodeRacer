using CodeRacer.Server.Models;

namespace CodeRacer.Server.Interfaces;

/// <summary>Writes and queues the emails of the password reset flow.</summary>
public interface IPasswordResetNotifier
{
    /// <summary>
    /// Queues the email with the reset link. When the email cannot be sent, the token with the given
    /// hash is deleted again, so a failed email does not use up the user's limit of active links.
    /// </summary>
    void SendResetLink(User user, string token, string tokenHash);

    /// <summary>Queues the email that tells the user the password was changed.</summary>
    void SendPasswordChanged(User user);
}
