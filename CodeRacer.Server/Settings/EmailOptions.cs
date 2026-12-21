using System.ComponentModel.DataAnnotations;

namespace CodeRacer.Server.Settings;

/// <summary>
/// Outgoing email settings bound from the "Email" configuration section.
/// With an <see cref="ApiKey"/>, emails go through Brevo's web API; otherwise with a <see cref="Host"/>
/// through SMTP; without either, nothing is sent (see LoggingEmailSender).
/// Keep <see cref="ApiKey"/>, <see cref="UserName"/> and <see cref="Password"/> in user secrets or environment
/// variables (Email__ApiKey, Email__UserName, Email__Password), never in a committed file.
/// </summary>
public class EmailOptions
{
    public const string SectionName = "Email";

    /// <summary>
    /// Brevo API key. Sending over HTTPS works on hosts that block the mail ports, such as Render's free plan,
    /// so it is used instead of <see cref="Host"/> when both are set.
    /// </summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>SMTP server, used when there is no <see cref="ApiKey"/>.</summary>
    public string Host { get; set; } = string.Empty;

    public int Port { get; set; } = 587;

    /// <summary>Use STARTTLS / TLS when talking to the SMTP server.</summary>
    public bool UseTls { get; set; } = true;

    public string UserName { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    /// <summary>Address the emails are sent from. Required once emails are really sent (no default).</summary>
    public string FromAddress { get; set; } = string.Empty;

    public string FromName { get; set; } = "CodeRacer";

    /// <summary>How long to wait for the mail server or Brevo before giving up on one email.</summary>
    [Range(5, 120)]
    public int TimeoutSeconds { get; set; } = 20;

    /// <summary>Which way emails are sent, from the settings that are present.</summary>
    public EmailDeliveryMode DeliveryMode =>
        !string.IsNullOrWhiteSpace(ApiKey) ? EmailDeliveryMode.BrevoApi
        : !string.IsNullOrWhiteSpace(Host) ? EmailDeliveryMode.Smtp
        : EmailDeliveryMode.LogOnly;
}
