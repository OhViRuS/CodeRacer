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
    IPasswordResetNotifier notifier,
    IOptions<PasswordResetOptions> options,
    TimeProvider timeProvider,
    ILogger<PasswordResetService> logger) : IPasswordResetService
{
    private readonly IUserRepository _userRepository = userRepository;
    private readonly IPasswordResetRepository _passwordResetRepository = passwordResetRepository;
    private readonly IAuthenticationService _authenticationService = authenticationService;
    private readonly ISecureTokenService _tokenService = tokenService;
    private readonly IPasswordResetNotifier _notifier = notifier;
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

        var token = _tokenService.GenerateToken();
        var tokenHash = _tokenService.ComputeHash(token);

        // The limit is checked and the token stored in one step, so parallel requests cannot exceed it.
        var added = await _passwordResetRepository.TryAddWithinLimitAsync(
            new PasswordResetToken
            {
                UserId = user.Id,
                TokenHash = tokenHash,
                CreatedAt = now,
                ExpiresAt = now.AddMinutes(_options.TokenLifetimeMinutes)
            },
            _options.MaxActiveTokensPerUser,
            now,
            cancellationToken);
        if (!added)
        {
            _logger.LogInformation("A password reset request was ignored: user {UserId} already has the maximum number of active links.", user.Id);
            return;
        }

        _notifier.SendResetLink(user, token, tokenHash);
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
        if (!PasswordRules.IsAcceptable(newPassword, confirmPassword))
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

        _notifier.SendPasswordChanged(user);
        return PasswordResetResult.Succeeded;
    }
}
