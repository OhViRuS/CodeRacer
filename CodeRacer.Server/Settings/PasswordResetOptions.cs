using System.ComponentModel.DataAnnotations;

namespace CodeRacer.Server.Settings;

/// <summary>
/// Password reset settings bound from the "PasswordReset" configuration section.
/// </summary>
public class PasswordResetOptions
{
    public const string SectionName = "PasswordReset";

    /// <summary>How long a reset link works.</summary>
    [Range(5, 1440)]
    public int TokenLifetimeMinutes { get; set; } = 30;

    /// <summary>
    /// How many unused, unexpired reset links one account can have at the same time. Further
    /// requests are ignored (with the same response), so nobody can flood an inbox with emails.
    /// </summary>
    [Range(1, 10)]
    public int MaxActiveTokensPerUser { get; set; } = 3;

    /// <summary>
    /// Address of the web app that the reset link points to, for example https://coderacer.example.
    /// The link is this address followed by <c>/?reset=TOKEN</c>. There is no default, so the app does
    /// not start without it instead of sending links that point to localhost; appsettings.Development.json
    /// and appsettings.Testing.json set it for local use.
    /// </summary>
    [Required]
    [Url]
    public string PublicBaseUrl { get; set; } = string.Empty;
}
