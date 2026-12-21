using CodeRacer.Server.Data;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Services;
using CodeRacer.Server.Settings;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry.Metrics;

namespace CodeRacer.Server.Startup;

/// <summary>
/// Health checks (/health/live and /health/ready) and live metrics (/metrics). Registering and mapping
/// are kept together here, so it is clear which endpoint shows what.
/// </summary>
public static class MonitoringSetup
{
    private const string ReadyTag = "ready";

    public static IServiceCollection AddCodeRacerMonitoring(this IServiceCollection services, bool metricsEnabled)
    {
        services.AddSingleton<ICodeRacerMetrics, CodeRacerMetrics>(); // shared counters, like the lobbies they count

        // Only collected when Metrics:Enabled is set: values that nobody can read would only cost memory and CPU.
        if (metricsEnabled)
        {
            services.AddOpenTelemetry()
                .WithMetrics(metrics => metrics
                    .AddAspNetCoreInstrumentation()          // HTTP requests, Kestrel and SignalR connections
                    .AddMeter(
                        CodeRacerMetrics.MeterName,          // lobbies, races and saved results
                        "Microsoft.EntityFrameworkCore",     // database queries
                        "System.Runtime")                    // CPU, memory, garbage collection
                    .AddPrometheusExporter());
        }

        // The tag says which endpoint runs a check (see MapCodeRacerMonitoring).
        services.AddHealthChecks()
            .AddDbContextCheck<CodeRacerDbContext>(
                tags: [ReadyTag],
                // By default the check only opens a connection. An empty or outdated database connects fine and
                // then requests fail, so check the schema instead:
                // - no pending migrations, which also covers indexes and constraints (two of our migrations only add
                //   unique indexes, so reading the tables alone would call a partly migrated database ready);
                // - one row read from each table, so a table or column missing despite the history also fails.
                customTestQuery: async (db, cancellationToken) =>
                {
                    // The in-memory provider used when Docker is unavailable has no migrations to check.
                    if (db.Database.IsRelational()
                        && (await db.Database.GetPendingMigrationsAsync(cancellationToken)).Any())
                    {
                        return false;
                    }

                    await db.CodeSnippets.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
                    await db.Users.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
                    await db.RaceResults.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
                    await db.PasswordResetTokens.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
                    return true;
                });
        return services;
    }

    public static WebApplication MapCodeRacerMonitoring(this WebApplication app, bool metricsEnabled)
    {
        // Live: the process runs and answers. It runs no checks, so a database outage never restarts the app.
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
        // Ready: the app can do its job (the database is reachable and migrated), so it may be sent traffic.
        app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains(ReadyTag) });

        if (metricsEnabled)
        {
            // The current values of every meter registered above, for Prometheus or a quick look in the browser.
            app.MapPrometheusScrapingEndpoint("/metrics");
        }
        else
        {
            // Otherwise the web page fallback would answer.
            app.Map("/metrics", () => Results.NotFound()).ExcludeFromDescription();
        }

        return app;
    }
}
