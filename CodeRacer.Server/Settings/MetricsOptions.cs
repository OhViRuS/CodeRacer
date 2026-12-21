namespace CodeRacer.Server.Settings;

/// <summary>Live metrics settings bound from the "Metrics" configuration section.</summary>
public class MetricsOptions
{
    public const string SectionName = "Metrics";

    /// <summary>
    /// Whether anyone can read the metrics at /metrics. Off unless it is turned on, because the
    /// address asks for no login; the Development and Testing settings turn it on.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>Reads <see cref="Enabled"/> while the app is still being set up, before options can be injected.</summary>
    public static bool IsEnabled(IConfiguration configuration) =>
        configuration.GetSection(SectionName).Get<MetricsOptions>()?.Enabled == true;
}
