using CodeRacer.Server.Hubs;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Settings;
using CodeRacer.Server.Startup;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

// Read once, because collecting metrics (AddCodeRacerMonitoring) and showing them (MapCodeRacerMonitoring) must agree.
var metricsEnabled = MetricsOptions.IsEnabled(builder.Configuration);

// Each area of the app registers its own services; see the classes in the Startup folder.
builder.Services
    .AddCodeRacerDatabase(builder.Configuration)
    .AddCodeRacerSnippets()
    .AddCodeRacerAccounts(builder.Configuration)
    .AddCodeRacerPasswordReset(builder.Configuration)
    .AddCodeRacerStatistics()
    .AddCodeRacerMultiplayer(builder.Configuration)
    .AddCodeRacerRequestLimits(builder.Configuration)
    .AddCodeRacerMonitoring(metricsEnabled);

builder.Services.AddControllers();
builder.Services.AddProblemDetails();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

// The system clock; tests replace it with a fixed point in time.
builder.Services.AddSingleton(TimeProvider.System);
// Source of randomness for picking a random snippet; tests can replace it with a seeded one.
builder.Services.AddSingleton(Random.Shared);

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var initializer = scope.ServiceProvider.GetRequiredService<IDatabaseInitializer>();
    await initializer.InitializeAsync(CancellationToken.None);
}

// The request pipeline. The order matters, so it stays here in one place.

// First, so that everything after it sees the visitor's address instead of the proxy's.
app.UseForwardedHeaders();

// Turns unhandled exceptions into RFC 7807 ProblemDetails JSON without leaking stack traces.
app.UseExceptionHandler();

app.UseDefaultFiles();
app.MapStaticAssets();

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

app.MapCodeRacerMonitoring(metricsEnabled);
app.MapControllers();
app.MapHub<RaceHub>("/hubs/race");

app.MapFallbackToFile("/index.html");

app.Run();
