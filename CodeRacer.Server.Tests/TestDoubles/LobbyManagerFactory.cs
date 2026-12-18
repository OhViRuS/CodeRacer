using CodeRacer.Server.Services;

namespace CodeRacer.Server.Tests.TestDoubles;

/// <summary>Builds a <see cref="LobbyManager"/> with the real scoring and lobby code parts.</summary>
public static class LobbyManagerFactory
{
    public static LobbyManager Create(TimeProvider clock) =>
        new(clock, new RaceProgressCalculator(), new RandomLobbyIdGenerator());
}
