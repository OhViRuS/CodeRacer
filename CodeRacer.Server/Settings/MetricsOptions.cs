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
}
