using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;

namespace CodeRacer.Server.Settings;

/// <summary>
/// Turns <see cref="ReverseProxyOptions"/> into the settings of ASP.NET Core's forwarded headers
/// middleware, which does nothing while the reverse proxy is not enabled.
/// </summary>
public sealed class ForwardedHeadersSetup(IOptions<ReverseProxyOptions> reverseProxy)
    : IConfigureOptions<ForwardedHeadersOptions>
{
    private readonly ReverseProxyOptions _reverseProxy = reverseProxy.Value;

    public void Configure(ForwardedHeadersOptions options)
    {
        if (!_reverseProxy.Enabled)
        {
            options.ForwardedHeaders = ForwardedHeaders.None;
            return;
        }

        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.ForwardedForHeaderName = _reverseProxy.ClientIpHeader;

        // The addresses of a host's proxies are not known in advance, and only they can reach the app.
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
    }
}
