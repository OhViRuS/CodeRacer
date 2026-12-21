using CodeRacer.Server.Data;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Services;
using CodeRacer.Server.Settings;
using Microsoft.EntityFrameworkCore;

namespace CodeRacer.Server.Startup;

/// <summary>The PostgreSQL database and what prepares it when the app starts.</summary>
public static class DatabaseSetup
{
    public static IServiceCollection AddCodeRacerDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        // The connection string comes from user secrets or the environment, never from the repository.
        services.AddDbContext<CodeRacerDbContext>(options =>
            options.UseNpgsql(DatabaseConnection.GetConnectionString(configuration)));

        // At startup: apply pending migrations, then add the starter snippets that are missing.
        services.AddScoped<ISnippetSeeder, JsonSnippetSeeder>();
        services.AddScoped<IDatabaseInitializer, DatabaseInitializer>();
        return services;
    }
}
