using System.ComponentModel.DataAnnotations;

namespace CodeRacer.Server.Settings;

/// <summary>
/// Settings for running behind a host's reverse proxy, bound from the "ReverseProxy" configuration
/// section. Without them every visitor seems to come from the proxy's address, so all of them would
/// share one rate limit.
/// </summary>
public class ReverseProxyOptions
{
    public const string SectionName = "ReverseProxy";

    /// <summary>
    /// Turn on only when the app cannot be reached except through the proxy. Anyone who can reach it
    /// directly could otherwise send the headers themselves and pretend to have another address.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>The header in which the proxy passes on the visitor's IP address. Its last address is used.</summary>
    [Required]
    public string ClientIpHeader { get; set; } = "X-Forwarded-For";
}
