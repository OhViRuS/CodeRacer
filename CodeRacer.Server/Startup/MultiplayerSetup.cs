using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Services;
using CodeRacer.Server.Settings;

namespace CodeRacer.Server.Startup;

/// <summary>Real-time multiplayer: lobbies, races and the lobby chat over SignalR.</summary>
public static class MultiplayerSetup
{
    public static IServiceCollection AddCodeRacerMultiplayer(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSignalR();

        // Shared active multiplayer lobbies. Decorated: the wrapper records lobby and race metrics.
        services.AddSingleton<IRaceProgressCalculator, RaceProgressCalculator>();
        services.AddSingleton<ILobbyIdGenerator, RandomLobbyIdGenerator>();
        services.AddSingleton<LobbyManager>();
        services.AddSingleton<ILobbyManager>(sp => new LobbyManagerMetricsDecorator(
            sp.GetRequiredService<LobbyManager>(),
            sp.GetRequiredService<ICodeRacerMetrics>()));
        // The same lobbies, for code that only finds them (Interface Segregation).
        services.AddSingleton<ILobbyLookup>(sp => sp.GetRequiredService<ILobbyManager>());

        // Who a player races as: the account from the token, or a checked guest name. Scoped like the repository it uses.
        services.AddScoped<IPlayerIdentityResolver, PlayerIdentityResolver>();

        // Lobby chat: its rules, the censored words, and a message limit that remembers every connection,
        // so it is shared.
        services.Configure<ChatOptions>(configuration.GetSection(ChatOptions.SectionName));
        services.AddSingleton<IChatCensor, WordListChatCensor>();
        services.AddSingleton<IChatRateLimiter, SlidingWindowChatRateLimiter>();
        services.AddSingleton<ILobbyChat, LobbyChat>();
        return services;
    }
}
