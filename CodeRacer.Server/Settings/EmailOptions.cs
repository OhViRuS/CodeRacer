namespace CodeRacer.Server.Settings;

/// <summary>
/// Outgoing email settings bound from the "Email" configuration section.
/// Without a <see cref="Host"/>, no email is sent (see LoggingEmailSender).
/// Keep <see cref="UserName"/> and <see cref="Password"/> in user secrets or environment variables
/// (Email__UserName, Email__Password), never in a committed file.
/// </summary>
public class EmailOptions
{
    public const string SectionName = "Email";

    /// <summary>SMTP server. Empty means email is not configured.</summary>
    public string Host { get; set; } = string.Empty;

    public int Port { get; set; } = 587;

    /// <summary>Use STARTTLS / TLS when talking to the SMTP server.</summary>
    public bool UseTls { get; set; } = true;

    public string UserName { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    /// <summary>Address the emails are sent from.</summary>
    public string FromAddress { get; set; } = "no-reply@coderacer.local";

    public string FromName { get; set; } = "CodeRacer";
}
