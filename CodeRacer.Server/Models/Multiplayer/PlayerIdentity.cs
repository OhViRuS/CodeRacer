namespace CodeRacer.Server.Models.Multiplayer;

/// <summary>The name a player is shown under, and their account id when they are signed in.</summary>
public sealed record PlayerIdentity(string UserName, Guid? UserId);
