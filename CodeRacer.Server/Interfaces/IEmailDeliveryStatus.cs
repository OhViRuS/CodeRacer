namespace CodeRacer.Server.Interfaces;

/// <summary>Whether a player who asks for an email, such as a password reset link, can actually get one.</summary>
public interface IEmailDeliveryStatus
{
    bool CanSendEmail { get; }
}
