using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using CodeRacer.Server.Settings;
using Microsoft.Extensions.Options;

namespace CodeRacer.Server.Services;

/// <summary>
/// Writes the emails of the password reset flow and hands them to the email queue. Kept apart from
/// <see cref="PasswordResetService"/> so the service only decides what happens, not how it is worded.
/// </summary>
public class PasswordResetNotifier(
    IEmailQueue emailQueue,
    IOptions<PasswordResetOptions> options,
    IServiceScopeFactory scopeFactory) : IPasswordResetNotifier
{
    private readonly IEmailQueue _emailQueue = emailQueue;
    private readonly PasswordResetOptions _options = options.Value;
    private readonly IServiceScopeFactory _scopeFactory = scopeFactory;

    public void SendResetLink(User user, string token, string tokenHash)
    {
        var link = $"{_options.PublicBaseUrl.TrimEnd('/')}/?reset={Uri.EscapeDataString(token)}";

        var body = $"""
            Hi {user.UserName},

            Someone asked to reset the password of your CodeRacer account. To choose a new password, open this link:

            {link}

            The link works once and expires in {_options.TokenLifetimeMinutes} minutes.

            If you did not ask for this, you can ignore this email. Your password has not been changed.
            """;

        _emailQueue.Enqueue(new EmailMessage(
            user.Email,
            "Reset your CodeRacer password",
            body,
            cancellationToken => ReleaseTokenAsync(tokenHash, cancellationToken)));
    }

    public void SendPasswordChanged(User user)
    {
        var body = $"""
            Hi {user.UserName},

            The password of your CodeRacer account was just changed.

            If this was you, there is nothing to do. If it was not, reset your password again right away.
            """;

        _emailQueue.Enqueue(new EmailMessage(user.Email, "Your CodeRacer password was changed", body));
    }

    // Runs in the background worker, after the request is over, so it needs a scope of its own.
    private async Task ReleaseTokenAsync(string tokenHash, CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IPasswordResetRepository>();
        await repository.RemoveByHashAsync(tokenHash, cancellationToken);
    }
}
