using System.Security.Claims;
using CodeRacer.Server.Models.Multiplayer;

namespace CodeRacer.Server.Interfaces;

/// <summary>Decides the name and account a player races under.</summary>
public interface IPlayerIdentityResolver
{
    /// <summary>
    /// Returns the signed-in user's own name and id, or for a guest the requested name.
    /// </summary>
    /// <exception cref="Exceptions.PlayerNameRejectedException">The guest name cannot be used.</exception>
    Task<PlayerIdentity> ResolveAsync(ClaimsPrincipal? user, string? requestedName, CancellationToken cancellationToken);
}
