using System.Threading.RateLimiting;
using CodeRacer.Server.Settings;
using Microsoft.Extensions.Options;

namespace CodeRacer.Server.Startup;

/// <summary>
/// Per-visitor limits on login, registration, search and password reset, and reading the visitor's own
/// address behind a host's proxy, which those limits need.
/// </summary>
public static class RequestLimitSetup
{
    public static IServiceCollection AddCodeRacerRequestLimits(this IServiceCollection services, IConfiguration configuration)
    {
        // Behind a host's proxy: the visitor's own address and scheme, which the per-IP rate limits below need.
        services.AddOptions<ReverseProxyOptions>()
            .Bind(configuration.GetSection(ReverseProxyOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<IConfigureOptions<ForwardedHeadersOptions>, ForwardedHeadersSetup>();

        services.Configure<RateLimitingOptions>(configuration.GetSection(RateLimitingOptions.SectionName));
        services.AddRateLimiter(options =>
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
        return services;
    }
}
