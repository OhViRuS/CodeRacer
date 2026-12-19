using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using CodeRacer.Server.Settings;
using Microsoft.Extensions.Options;

namespace CodeRacer.Server.Services;

/// <summary>
/// Forgotten password flow. A reset link holds a random token; only its hash is stored. The link
/// works once and expires after <see cref="PasswordResetOptions.TokenLifetimeMinutes"/>.
/// </summary>
public class PasswordResetService(
    IUserRepository userRepository,
    IPasswordResetRepository passwordResetRepository,
    IAuthenticationService authenticationService,
    ISecureTokenService tokenService,
    IEmailQueue emailQueue,
    IOptions<PasswordResetOptions> options,
    TimeProvider timeProvider,
    ILogger<PasswordResetService> logger) : IPasswordResetService
{
    private const int MinimumPasswordLength = 8;

    private readonly IUserRepository _userRepository = userRepository;
    private readonly IPasswordResetRepository _passwordResetRepository = passwordResetRepository;
    private readonly IAuthenticationService _authenticationService = authenticationService;
    private readonly ISecureTokenService _tokenService = tokenService;
    private readonly IEmailQueue _emailQueue = emailQueue;
    private readonly PasswordResetOptions _options = options.Value;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly ILogger<PasswordResetService> _logger = logger;

    public async Task RequestResetAsync(string email, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(email))
        {
            return;
        }

        var user = await _userRepository.FindByEmailAsync(email.Trim(), cancellationToken);
        if (user == null || user.Id == GuestAccount.Id)
        {
            return;
        }

        var now = _timeProvider.GetUtcNow().UtcDateTime;

        await _passwordResetRepository.RemoveExpiredAsync(user.Id, now, cancellationToken);

        var activeTokens = await _passwordResetRepository.CountActiveAsync(user.Id, now, cancellationToken);
        if (activeTokens >= _options.MaxActiveTokensPerUser)
        {
            _logger.LogInformation("A password reset request was ignored: user {UserId} already has {Count} active links.", user.Id, activeTokens);
            return;
        }

        var token = _tokenService.GenerateToken();
        await _passwordResetRepository.AddAsync(
            new PasswordResetToken
            {
                UserId = user.Id,
                TokenHash = _tokenService.ComputeHash(token),
                CreatedAt = now,
                ExpiresAt = now.AddMinutes(_options.TokenLifetimeMinutes)
            },
            cancellationToken);

        _emailQueue.Enqueue(CreateResetEmail(user, token));
    }

    public async Task<PasswordResetResult> ResetPasswordAsync(
        string token,
        string newPassword,
        string confirmPassword,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(token))
        {
            return PasswordResetResult.InvalidToken;
        }

        var stored = await _passwordResetRepository.FindByHashAsync(_tokenService.ComputeHash(token), cancellationToken);
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        if (stored == null || stored.ExpiresAt <= now)
        {
            return PasswordResetResult.InvalidToken;
        }

        // Checked after the token and before it is used up, so a typo does not burn the link.
        if (string.IsNullOrWhiteSpace(newPassword)
            || newPassword != confirmPassword
            || newPassword.Length < MinimumPasswordLength)
        {
            return PasswordResetResult.InvalidPassword;
        }

        var user = await _passwordResetRepository.RedeemAsync(
            stored,
            _authenticationService.HashPassword(newPassword),
            cancellationToken);
        if (user == null)
        {
            return PasswordResetResult.InvalidToken;
        }

        _emailQueue.Enqueue(CreatePasswordChangedEmail(user));
        return PasswordResetResult.Succeeded;
    }

    private EmailMessage CreateResetEmail(User user, string token)
    {
        var link = $"{_options.PublicBaseUrl.TrimEnd('/')}/?reset={Uri.EscapeDataString(token)}";

        var body = $"""
            Hi {user.UserName},

            Someone asked to reset the password of your CodeRacer account. To choose a new password, open this link:

            {link}

            The link works once and expires in {_options.TokenLifetimeMinutes} minutes.

            If you did not ask for this, you can ignore this email. Your password has not been changed.
            """;

        return new EmailMessage(user.Email, "Reset your CodeRacer password", body);
    }

    private static EmailMessage CreatePasswordChangedEmail(User user)
    {
        var body = $"""
            Hi {user.UserName},

            The password of your CodeRacer account was just changed.

            If this was you, there is nothing to do. If it was not, reset your password again right away.
            """;

        return new EmailMessage(user.Email, "Your CodeRacer password was changed", body);
    }
}
