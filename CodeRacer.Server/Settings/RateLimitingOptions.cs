namespace CodeRacer.Server.Settings;

/// <summary>
/// Per-IP fixed-window rate limiting settings bound from the "RateLimiting" configuration section.
/// Protects anonymous endpoints (user search, login, registration) from scraping and brute-force traffic.
/// </summary>
public class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    public const string UserSearchPolicy = "UserSearch";

    public const string AuthPolicy = "Auth";

    public FixedWindowPolicyOptions UserSearch { get; set; } = new()
    {
        PermitLimit = 30,
        WindowSeconds = 60
    };

    public FixedWindowPolicyOptions Auth { get; set; } = new()
    {
        PermitLimit = 10,
        WindowSeconds = 60
    };
}

public class FixedWindowPolicyOptions
{
    public int PermitLimit { get; set; } = 30;

    public int WindowSeconds { get; set; } = 60;
}
