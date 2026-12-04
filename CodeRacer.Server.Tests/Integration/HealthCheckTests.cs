using System.Net;
using CodeRacer.Server.Data;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Migrations;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using NSubstitute;

namespace CodeRacer.Server.Tests.Integration;

/// <summary>
/// /health/live answers whenever the process runs; /health/ready only when the database is reachable and migrated.
/// </summary>
[Collection(IntegrationTestCollection.Name)]
public class HealthCheckTests(CodeRacerWebApplicationFactory factory)
{
    private const string LivePath = "/health/live";
    private const string ReadyPath = "/health/ready";

    // Port 1 is never a PostgreSQL server, so the connection is refused straight away.
    private const string UnreachableConnectionString =
        "Host=127.0.0.1;Port=1;Database=coderacer;Username=coderacer;Password=coderacer;Timeout=2";

    [Fact]
    public async Task Live_ReturnsHealthy()
    {
        var response = await factory.CreateClient().GetAsync(LivePath);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Ready_MigratedDatabase_ReturnsHealthy()
    {
        var response = await factory.CreateClient().GetAsync(ReadyPath);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Ready_DatabaseUnreachable_ReturnsServiceUnavailable_WhileLiveStaysHealthy()
    {
        await using var app = WithDatabase(options => options.UseNpgsql(UnreachableConnectionString));
        var client = app.CreateClient();

        var live = await client.GetAsync(LivePath);
        var ready = await client.GetAsync(ReadyPath);

        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
        Assert.Equal("Unhealthy", await ready.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Ready_DatabaseWithoutTables_ReturnsServiceUnavailable()
    {
        // An empty SQLite database opens fine but has no tables: the same as a PostgreSQL
        // database that was never migrated. A plain connection check would call it healthy.
        await using var app = WithDatabase(options => options.UseSqlite("Data Source=:memory:"));

        var ready = await app.CreateClient().GetAsync(ReadyPath);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
    }

    [Fact]
    public async Task Ready_DatabaseMigratedOnlyToInitialCreate_ReturnsServiceUnavailable()
    {
        // Every table exists after InitialCreate, but the later migrations' unique indexes do not.
        // Needs the PostgreSQL Testcontainer; CI always has it, so the test only returns early on a
        // machine without Docker, where the in-memory fallback has no migrations at all.
        string? testDatabase;
        using (var scope = factory.Services.CreateScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<CodeRacerDbContext>().Database;
            if (!database.IsRelational())
            {
                return;
            }

            testDatabase = database.GetConnectionString();
        }

        var partlyMigrated = new NpgsqlConnectionStringBuilder(testDatabase)
        {
            Database = $"coderacer_partly_migrated_{Guid.NewGuid():N}"
        }.ConnectionString;

        var options = new DbContextOptionsBuilder<CodeRacerDbContext>().UseNpgsql(partlyMigrated).Options;
        await using (var context = new CodeRacerDbContext(options))
        {
            // Creates the database and applies migrations up to and including InitialCreate only.
            await context.GetService<IMigrator>().MigrateAsync(nameof(InitialCreate));
        }

        await using var app = WithDatabase(builder => builder.UseNpgsql(partlyMigrated));

        var ready = await app.CreateClient().GetAsync(ReadyPath);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
    }

    /// <summary>
    /// Starts a copy of the app on another database. Startup migrations and seeding are skipped,
    /// because they would fail on a broken database before the health check could report it.
    /// </summary>
    private WebApplicationFactory<Program> WithDatabase(Action<DbContextOptionsBuilder> configure) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<CodeRacerDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<CodeRacerDbContext>>();
            services.AddDbContext<CodeRacerDbContext>(configure);

            services.RemoveAll<IDatabaseInitializer>();
            services.AddSingleton(Substitute.For<IDatabaseInitializer>());
        }));
}
