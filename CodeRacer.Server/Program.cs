using CodeRacer.Server.Data;
using CodeRacer.Server.Hubs;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Repositories;
using CodeRacer.Server.Services;
using CodeRacer.Server.Settings;
using CodeRacer.Server.Strategies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenTelemetry.Metrics;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
builder.Services.AddSignalR();

builder.Services.AddDbContext<CodeRacerDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("CodeRacer")));

// Register repositories (scoped: new instance per HTTP request)
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IRaceResultRepository, RaceResultRepository>();
builder.Services.AddScoped<ILeaderboardSortStrategy, TypingSpeedLeaderboardSortStrategy>();
builder.Services.AddScoped<ILeaderboardSortStrategy, AccuracyLeaderboardSortStrategy>();
builder.Services.AddScoped<ILeaderboardSortStrategy, CompletionTimeLeaderboardSortStrategy>();
builder.Services.AddScoped<ICodeSnippetRepository, CodeSnippetRepository>();
builder.Services.AddScoped<ICodeSnippetProvider>(sp => sp.GetRequiredService<ICodeSnippetRepository>());

// Register services (scoped: new instance per HTTP request)
builder.Services.AddScoped<IAuthenticationService, AuthenticationService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IUserStatisticsService, UserStatisticsService>();
// Decorated: the wrapper counts saved results, the real service stays unchanged.
builder.Services.AddScoped<RaceResultService>();
builder.Services.AddScoped<IRaceResultService>(services => new RaceResultServiceMetricsDecorator(
    services.GetRequiredService<RaceResultService>(),
    services.GetRequiredService<ICodeRacerMetrics>()));
builder.Services.AddScoped<ILeaderboardService, LeaderboardService>();
builder.Services.AddSingleton<IRecommendationRule, StarterRecommendationRule>();
builder.Services.AddSingleton<IRecommendationRule, AccuracyPracticeRecommendationRule>();
builder.Services.AddSingleton<IRecommendationRule, LevelUpRecommendationRule>();
builder.Services.AddSingleton<IRecommendationRule, ExploreNewRecommendationRule>();
builder.Services.AddSingleton<IRecommendationRule, SpeedPracticeRecommendationRule>();
builder.Services.AddScoped<IRecommendationService, RecommendationService>();
builder.Services.AddSingleton<ILeaderboardCache, LeaderboardCache>(); // shared by all requests
builder.Services.AddSingleton<ICodeRacerMetrics, CodeRacerMetrics>(); // shared counters, like the lobbies they count
// Shared active multiplayer lobbies. Decorated: the wrapper records lobby and race metrics.
builder.Services.AddSingleton<LobbyManager>();
builder.Services.AddSingleton<ILobbyManager>(services => new LobbyManagerMetricsDecorator(
    services.GetRequiredService<LobbyManager>(),
    services.GetRequiredService<ICodeRacerMetrics>()));

// Live metrics, exported at /metrics in Prometheus format (mapped below).
builder.Services.AddOpenTelemetry()
    .WithMetrics(metrics => metrics
        .AddAspNetCoreInstrumentation()          // HTTP requests, Kestrel and SignalR connections
        .AddMeter(
            CodeRacerMetrics.MeterName,          // lobbies, races and saved results
            "Microsoft.EntityFrameworkCore",     // database queries
            "System.Runtime")                    // CPU, memory, garbage collection
        .AddPrometheusExporter());

// The system clock; tests replace it with a fixed point in time.
builder.Services.AddSingleton(TimeProvider.System);

// Source of randomness for picking a random snippet; tests can replace it with a seeded one.
builder.Services.AddSingleton(Random.Shared);

// JWT settings: bound once, validated at startup, used both to issue and to validate tokens.
builder.Services.AddOptions<JwtOptions>()
    .Bind(builder.Configuration.GetSection(JwtOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();

builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>>((bearerOptions, jwtOptions) =>
    {
        bearerOptions.TokenValidationParameters = jwtOptions.Value.CreateValidationParameters();
        bearerOptions.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                if (!string.IsNullOrEmpty(accessToken)
                    && context.HttpContext.Request.Path.StartsWithSegments("/hubs/race"))
                {
                    context.Token = accessToken;
                }

                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddScoped<ISnippetSeeder, JsonSnippetSeeder>();
builder.Services.AddScoped<IDatabaseInitializer, DatabaseInitializer>();
builder.Services.AddSingleton<ISourceFileImporter, SourceFileImporter>();
builder.Services.AddSingleton<ISourceSnippetExtractor, SourceSnippetExtractor>();

// Health checks: the tag says which endpoint runs a check (see the MapHealthChecks calls below).
builder.Services.AddHealthChecks()
    .AddDbContextCheck<CodeRacerDbContext>(
        tags: ["ready"],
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
            return true;
        });

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var initializer = scope.ServiceProvider.GetRequiredService<IDatabaseInitializer>();
    await initializer.InitializeAsync(CancellationToken.None);
}

app.UseDefaultFiles();
app.MapStaticAssets();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/openapi/v1.json", "CodeRacer API v1");
    });
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

// Live: the process runs and answers. It runs no checks, so a database outage never restarts the app.
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
// Ready: the app can do its job (the database is reachable and migrated), so it may be sent traffic.
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });
// Metrics: the current values of every meter registered above, for Prometheus or a quick look in the browser.
app.MapPrometheusScrapingEndpoint("/metrics");

app.MapControllers();
app.MapHub<RaceHub>("/hubs/race");

app.MapFallbackToFile("/index.html");

app.Run();
