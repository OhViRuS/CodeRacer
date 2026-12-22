using System.Net;
using System.Net.Http.Json;
using CodeRacer.Server.Data;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Migrations;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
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
        "Host=127.0.0.1;Port=1;Database=coderacer;Username=nobody;Password=not-used;Timeout=2";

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
        // database that was never migrated. A plain connection check would call it healthy;
        // the ready check sees that every migration is pending.
        await using var app = WithDatabase(options => options.UseSqlite("Data Source=:memory:"));

        var ready = await app.CreateClient().GetAsync(ReadyPath);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
    }

    [Fact]
    public async Task Ready_DatabaseMigratedOnlyToInitialCreate_ReturnsServiceUnavailable()
    {
        // Every table exists after InitialCreate, but the later migrations' unique indexes do not.
        var partlyMigrated = await CreateDatabaseAsync(nameof(InitialCreate));
        if (partlyMigrated is null)
        {
            return;
        }

        await using var app = WithDatabase(builder => builder.UseNpgsql(partlyMigrated));

        var ready = await app.CreateClient().GetAsync(ReadyPath);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
    }

    [Fact]
    public async Task Ready_TableMissingDespiteMigrationHistory_ReturnsServiceUnavailable()
    {
        // Every migration is recorded as applied, so the pending-migrations check passes;
        // only reading from each table finds that RaceResults is gone.
        var migratedThenDropped = await CreateDatabaseAsync(targetMigration: null);
        if (migratedThenDropped is null)
        {
            return;
        }

        await using (var context = CreateContext(migratedThenDropped))
        {
            await context.Database.ExecuteSqlRawAsync("""DROP TABLE "RaceResults";""");
        }

        await using var app = WithDatabase(builder => builder.UseNpgsql(migratedThenDropped));

        var ready = await app.CreateClient().GetAsync(ReadyPath);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
    }

    [Fact]
    public async Task Ready_PasswordResetTokensTableMissing_ReturnsServiceUnavailable()
    {
        // Same as above for the password reset table, which the ready check has to read as well.
        var migratedThenDropped = await CreateDatabaseAsync(targetMigration: null);
        if (migratedThenDropped is null)
        {
            return;
        }

        await using (var context = CreateContext(migratedThenDropped))
        {
            await context.Database.ExecuteSqlRawAsync("""DROP TABLE "PasswordResetTokens";""");
        }

        await using var app = WithDatabase(builder => builder.UseNpgsql(migratedThenDropped));

        var ready = await app.CreateClient().GetAsync(ReadyPath);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, ready.StatusCode);
    }

    [Fact]
    public void DatabaseModel_HasNoPendingModelChanges()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CodeRacerDbContext>();
        if (!db.Database.IsRelational())
        {
            return;
        }

        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Theory]
    [InlineData("Testing")]
    [InlineData("Development")]
    public async Task UnhandledException_Returns500ProblemDetailsWithoutStackTrace(string environment)
    {
        const string secretFailure = "Sensitive internal failure detail";
        var failingRepository = Substitute.For<ICodeSnippetRepository>();
        failingRepository
            .GetSnippetsAsync(default, default, default, default)
            .ReturnsForAnyArgs(Task.FromException<IReadOnlyList<CodeRacer.Server.Models.CodeSnippet>>(
                new InvalidOperationException(secretFailure)));

        await using var app = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<ICodeSnippetRepository>();
                services.AddSingleton(failingRepository);
            });
        });

        var response = await app.CreateClient().GetAsync("/api/codesnippets");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain(secretFailure, body, StringComparison.Ordinal);
        Assert.DoesNotContain("InvalidOperationException", body, StringComparison.Ordinal);

        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(500, problem.Status);
    }

    /// <summary>
    /// Creates a new database on the test PostgreSQL server, migrated up to and including
    /// <paramref name="targetMigration"/> (every migration when null), and returns its connection string.
    /// Returns null on a machine without Docker, where the in-memory fallback has no migrations at all;
    /// CI always has the PostgreSQL Testcontainer, so the tests using it always run there.
    /// </summary>
    private async Task<string?> CreateDatabaseAsync(string? targetMigration)
    {
        string? testDatabase;
        using (var scope = factory.Services.CreateScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<CodeRacerDbContext>().Database;
            if (!database.IsRelational())
            {
                return null;
            }

            testDatabase = database.GetConnectionString();
        }

        var connectionString = new NpgsqlConnectionStringBuilder(testDatabase)
        {
            Database = $"coderacer_health_{Guid.NewGuid():N}"
        }.ConnectionString;

        await using var context = CreateContext(connectionString);
        await context.GetService<IMigrator>().MigrateAsync(targetMigration);
        return connectionString;
    }

    private static CodeRacerDbContext CreateContext(string connectionString) =>
        new(new DbContextOptionsBuilder<CodeRacerDbContext>().UseNpgsql(connectionString).Options);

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
