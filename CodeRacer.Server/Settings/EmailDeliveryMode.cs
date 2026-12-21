namespace CodeRacer.Server.Settings;

/// <summary>How emails leave the app, decided by which settings are present (see EmailOptions.DeliveryMode).</summary>
public enum EmailDeliveryMode
{
    /// <summary>Nothing is sent. In Development the email, with its link, is written to the log.</summary>
    LogOnly,

    /// <summary>Through an SMTP mail server (Email:Host).</summary>
    Smtp,

    /// <summary>Through Brevo's web API over HTTPS (Email:ApiKey), which works where mail ports are blocked.</summary>
    BrevoApi
}
