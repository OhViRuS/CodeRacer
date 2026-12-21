using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Repositories;
using CodeRacer.Server.Services;
using CodeRacer.Server.Settings;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;

namespace CodeRacer.Server.Startup;

/// <summary>Accounts and login: registering, signing in, and checking the login token on every request.</summary>
public static class AccountSetup
{
    private const string RaceHubPath = "/hubs/race";

    public static IServiceCollection AddCodeRacerAccounts(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IAuthenticationService, AuthenticationService>();
        services.AddScoped<IUserService, UserService>();

        // JWT settings: bound once, validated at startup, used both to issue and to validate tokens.
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        // Development and the tests get a random key when none is set, so none is kept in the repository.
        services.AddSingleton<IPostConfigureOptions<JwtOptions>, LocalJwtKeyGenerator>();

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer();

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearerOptions, jwtOptions) =>
            {
                bearerOptions.TokenValidationParameters = jwtOptions.Value.CreateValidationParameters();
                bearerOptions.Events = new JwtBearerEvents
                {
                    // A browser cannot add headers to a WebSocket, so the race hub gets the token in the URL.
                    OnMessageReceived = context =>
                    {
                        var accessToken = context.Request.Query["access_token"];
                        if (!string.IsNullOrEmpty(accessToken)
                            && context.HttpContext.Request.Path.StartsWithSegments(RaceHubPath))
                        {
                            context.Token = accessToken;
                        }

                        return Task.CompletedTask;
                    }
                };
            });

        services.AddAuthorization();
        return services;
    }
}
