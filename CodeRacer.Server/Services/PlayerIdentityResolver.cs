using System.Security.Claims;
using CodeRacer.Server.Exceptions;
using CodeRacer.Server.Extensions;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using CodeRacer.Server.Models.Multiplayer;

namespace CodeRacer.Server.Services;

/// <summary>
/// Signed-in players race under the name and id from their token. Guests choose a name, which must be
/// short enough and must not belong to a registered user, so nobody can pose as someone with an account.
/// </summary>
public sealed class PlayerIdentityResolver(IUserRepository userRepository) : IPlayerIdentityResolver
{
    /// <summary>Same limit as a registered user name (see User).</summary>
    public const int MaxUserNameLength = 50;

    private readonly IUserRepository _userRepository = userRepository;

    public async Task<PlayerIdentity> ResolveAsync(
        ClaimsPrincipal? user,
        string? requestedName,
        CancellationToken cancellationToken)
    {
        var isSignedIn = user?.Identity?.IsAuthenticated == true;
        var userId = isSignedIn && user!.TryGetUserId(out var id) && id != GuestAccount.Id ? id : (Guid?)null;

        var tokenName = isSignedIn ? user!.FindFirst(ClaimTypes.Name)?.Value?.Trim() : null;
        if (!string.IsNullOrEmpty(tokenName))
        {
            return new PlayerIdentity(tokenName, userId);
        }

        return new PlayerIdentity(await ResolveGuestNameAsync(requestedName, cancellationToken), userId);
    }

    private async Task<string> ResolveGuestNameAsync(string? requestedName, CancellationToken cancellationToken)
    {
        var trimmed = requestedName?.Trim();
        if (string.IsNullOrEmpty(trimmed) || GuestAccount.IsReservedUserName(trimmed))
        {
            return GuestAccount.UserName;
        }

        if (trimmed.Length > MaxUserNameLength)
        {
            throw new PlayerNameRejectedException($"User name must be at most {MaxUserNameLength} characters.");
        }

        if (await _userRepository.UserNameExistsAsync(trimmed, cancellationToken))
        {
            throw new PlayerNameRejectedException(
                $"User name '{trimmed}' belongs to a registered user. Please sign in to use it.");
        }

        return trimmed;
    }
}
