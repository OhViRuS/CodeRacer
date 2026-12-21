using System.Threading.RateLimiting;
using CodeRacer.Server.Data;
using CodeRacer.Server.Hubs;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Repositories;
using CodeRacer.Server.Services;
using CodeRacer.Server.Services.Email;
using CodeRacer.Server.Services.Profile;
using CodeRacer.Server.Services.SnippetExtraction;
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

// The connection string comes from user secrets or the environment, never from the repository.
builder.Services.AddDbContext<CodeRacerDbContext>(options =>
    options.UseNpgsql(DatabaseConnection.GetConnectionString(builder.Configuration)));

// Register repositories (scoped: new instance per HTTP request)
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IPasswordResetRepository, PasswordResetRepository>();
// One repository per request behind four small interfaces, so each service asks only for the
// queries it uses (Interface Segregation) and all of them share the request's DbContext.
builder.Services.AddScoped<RaceResultRepository>();
builder.Services.AddScoped<IRaceResultRepository>(sp => sp.GetRequiredService<RaceResultRepository>());
builder.Services.AddScoped<IRaceHistoryQueries>(sp => sp.GetRequiredService<RaceResultRepository>());
builder.Services.AddScoped<IRaceStatisticsQueries>(sp => sp.GetRequiredService<RaceResultRepository>());
builder.Services.AddScoped<ILeaderboardQueries>(sp => sp.GetRequiredService<RaceResultRepository>());
builder.Services.AddScoped<ILeaderboardSortStrategy, TypingSpeedLeaderboardSortStrategy>();
builder.Services.AddScoped<ILeaderboardSortStrategy, AccuracyLeaderboardSortStrategy>();
builder.Services.AddScoped<ILeaderboardSortStrategy, CompletionTimeLeaderboardSortStrategy>();
builder.Services.AddScoped<ICodeSnippetRepository, CodeSnippetRepository>();
builder.Services.AddScoped<ICodeSnippetProvider>(sp => sp.GetRequiredService<ICodeSnippetRepository>());

// Register services (scoped: new instance per HTTP request)
builder.Services.AddScoped<IAuthenticationService, AuthenticationService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IPasswordResetService, PasswordResetService>();
builder.Services.AddSingleton<IPasswordResetNotifier, PasswordResetNotifier>();
builder.Services.AddSingleton<ISecureTokenService, SecureTokenService>();
// Profile: the service loads the data; the skill level rules, history sections and best
// leaderboard placement are separate parts.
builder.Services.AddSingleton<ISkillLevelClassifier, SkillLevelClassifier>();
builder.Services.AddSingleton<IRaceHistorySummarizer, RaceHistorySummarizer>();
builder.Services.AddScoped<IBestLeaderboardRankFinder, BestLeaderboardRankFinder>(); // uses the scoped repository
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
builder.Services.AddSingleton<IRaceProgressCalculator, RaceProgressCalculator>();
builder.Services.AddSingleton<ILobbyIdGenerator, RandomLobbyIdGenerator>();
builder.Services.AddSingleton<LobbyManager>();
builder.Services.AddSingleton<ILobbyManager>(services => new LobbyManagerMetricsDecorator(
    services.GetRequiredService<LobbyManager>(),
    services.GetRequiredService<ICodeRacerMetrics>()));
// Lobby chat: its rules, the censored words, and a message limit that remembers every connection,
// so it is shared.
builder.Services.Configure<ChatOptions>(builder.Configuration.GetSection(ChatOptions.SectionName));
builder.Services.AddSingleton<IChatCensor, WordListChatCensor>();
builder.Services.AddSingleton<IChatRateLimiter, SlidingWindowChatRateLimiter>();
builder.Services.AddSingleton<ILobbyChat, LobbyChat>();

// Live metrics, exported at /metrics in Prometheus format (mapped below). Only collected when
// Metrics:Enabled is set: values that nobody can read would only cost memory and CPU.
var metricsEnabled = builder.Configuration.GetSection(MetricsOptions.SectionName).Get<MetricsOptions>()?.Enabled == true;
if (metricsEnabled)
{
    builder.Services.AddOpenTelemetry()
        .WithMetrics(metrics => metrics
            .AddAspNetCoreInstrumentation()          // HTTP requests, Kestrel and SignalR connections
            .AddMeter(
                CodeRacerMetrics.MeterName,          // lobbies, races and saved results
                "Microsoft.EntityFrameworkCore",     // database queries
                "System.Runtime")                    // CPU, memory, garbage collection
            .AddPrometheusExporter());
}

// Password reset settings (token lifetime, link address): bound once and validated at startup.
builder.Services.AddOptions<PasswordResetOptions>()
    .Bind(builder.Configuration.GetSection(PasswordResetOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

// Email: requests put emails in a queue and return at once; a background worker sends them.
// Without Email:Host nothing is sent (see LoggingEmailSender), so the app runs without a mail server.
builder.Services.AddSingleton<IValidateOptions<EmailOptions>, EmailOptionsValidator>();
builder.Services.AddOptions<EmailOptions>()
    .Bind(builder.Configuration.GetSection(EmailOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddSingleton<EmailQueue>();
builder.Services.AddSingleton<IEmailQueue>(services => services.GetRequiredService<EmailQueue>());
builder.Services.AddSingleton<IEmailSender>(services =>
    string.IsNullOrWhiteSpace(services.GetRequiredService<IOptions<EmailOptions>>().Value.Host)
        ? ActivatorUtilities.CreateInstance<LoggingEmailSender>(services)
        : ActivatorUtilities.CreateInstance<SmtpEmailSender>(services));
builder.Services.AddHostedService<EmailDispatcher>();

// The system clock; tests replace it with a fixed point in time.
builder.Services.AddSingleton(TimeProvider.System);

// Source of randomness for picking a random snippet; tests can replace it with a seeded one.
builder.Services.AddSingleton(Random.Shared);

// JWT settings: bound once, validated at startup, used both to issue and to validate tokens.
builder.Services.AddOptions<JwtOptions>()
    .Bind(builder.Configuration.GetSection(JwtOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();
// Development and the tests get a random key when none is set, so none is kept in the repository.
builder.Services.AddSingleton<IPostConfigureOptions<JwtOptions>, LocalJwtKeyGenerator>();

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

// Behind a host's proxy: the visitor's own address and scheme, which the per-IP rate limits below need.
builder.Services.AddOptions<ReverseProxyOptions>()
    .Bind(builder.Configuration.GetSection(ReverseProxyOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddSingleton<IConfigureOptions<ForwardedHeadersOptions>, ForwardedHeadersSetup>();

builder.Services.Configure<RateLimitingOptions>(
    builder.Configuration.GetSection(RateLimitingOptions.SectionName));

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    static string PartitionKey(HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    // Every policy is a per-IP fixed window; only the name and the settings it reads differ.
    void AddPerIpPolicy(string policyName, Func<RateLimitingOptions, FixedWindowPolicyOptions> selectSettings) =>
        options.AddPolicy(policyName, context =>
        {
            var policy = selectSettings(
                context.RequestServices.GetRequiredService<IOptions<RateLimitingOptions>>().Value);

            return RateLimitPartition.GetFixedWindowLimiter(
                PartitionKey(context),
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = Math.Max(1, policy.PermitLimit),
                    Window = TimeSpan.FromSeconds(Math.Max(1, policy.WindowSeconds)),
                    QueueLimit = 0
                });
        });

    AddPerIpPolicy(RateLimitingOptions.UserSearchPolicy, limits => limits.UserSearch);
    AddPerIpPolicy(RateLimitingOptions.PasswordResetPolicy, limits => limits.PasswordReset);
    AddPerIpPolicy(RateLimitingOptions.AuthPolicy, limits => limits.Auth);
});

builder.Services.AddScoped<ISnippetSeeder, JsonSnippetSeeder>();
builder.Services.AddScoped<IDatabaseInitializer, DatabaseInitializer>();
builder.Services.AddSingleton<ISourceFileImporter, SourceFileImporter>();
// Snippet extraction: one parser per language family, plus a shared formatter and filter.
builder.Services.AddSingleton<IBlockStartFinder, MethodSignatureFinder>();
builder.Services.AddSingleton<IBlockEndFinder, StructuralBraceMatcher>();
builder.Services.AddSingleton<ICodeBlockParser, BraceBlockParser>();
builder.Services.AddSingleton<ICodeBlockParser, PythonBlockParser>();
builder.Services.AddSingleton<ISnippetFormatter, DedentSnippetFormatter>();
builder.Services.AddSingleton<ISnippetFilter, LineCountSnippetFilter>();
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
            await db.PasswordResetTokens.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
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

// First, so that everything after it sees the visitor's address instead of the proxy's.
app.UseForwardedHeaders();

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

// A host's proxy already sends visitors to HTTPS, and its own requests, such as health checks, use HTTP.
if (!app.Services.GetRequiredService<IOptions<ReverseProxyOptions>>().Value.Enabled)
{
    app.UseHttpsRedirection();
}

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

// Live: the process runs and answers. It runs no checks, so a database outage never restarts the app.
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
// Ready: the app can do its job (the database is reachable and migrated), so it may be sent traffic.
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });
// Metrics: the current values of every meter registered above, for Prometheus or a quick look in the browser.
if (metricsEnabled)
{
    app.MapPrometheusScrapingEndpoint("/metrics");
}
else
{
    // Otherwise the fallback below would answer with the web page.
    app.Map("/metrics", () => Results.NotFound()).ExcludeFromDescription();
}

app.MapControllers();
app.MapHub<RaceHub>("/hubs/race");

app.MapFallbackToFile("/index.html");

app.Run();
