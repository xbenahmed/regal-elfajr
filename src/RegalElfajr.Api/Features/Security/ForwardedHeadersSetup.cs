using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;

namespace RegalElfajr.Api.Features.Security;

/// <summary>
/// Real client IP behind Cloudflare: reads <c>CF-Connecting-IP</c>, but only when the TCP sender is a configured
/// Cloudflare range (or an explicitly trusted proxy such as a local Cloudflare Tunnel). Anyone else's header is ignored.
/// </summary>
public static class ForwardedHeadersSetup
{
    public const string CloudflareHeader = "CF-Connecting-IP";

    public static IServiceCollection AddAppForwardedHeaders(this IServiceCollection services)
    {
        services.AddOptions<ForwardedHeadersOptions>().Configure<IOptions<SecurityOptions>>((o, security) =>
        {
            var s = security.Value;
            o.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
            o.ForwardedForHeaderName = CloudflareHeader;
            o.ForwardLimit = 1;
            o.RequireHeaderSymmetry = false;
            // The defaults trust loopback; we trust only what is configured.
            o.KnownProxies.Clear();
            o.KnownIPNetworks.Clear();

            foreach (var range in s.CloudflareRanges)
            {
                if (!System.Net.IPNetwork.TryParse(range, out var network))
                    throw new InvalidOperationException($"Security:CloudflareRanges contains an invalid CIDR range: '{range}'.");
                o.KnownIPNetworks.Add(network);
            }
            foreach (var proxy in s.TrustedProxies)
            {
                if (!IPAddress.TryParse(proxy, out var address))
                    throw new InvalidOperationException($"Security:TrustedProxies contains an invalid IP address: '{proxy}'.");
                o.KnownProxies.Add(address);
            }
        });
        return services;
    }

    public static IApplicationBuilder UseAppForwardedHeaders(this IApplicationBuilder app)
    {
        var security = app.ApplicationServices.GetRequiredService<IOptions<SecurityOptions>>().Value;
        // Resolving the options now makes a bad range fail the start (and name the entry) instead of the first request.
        _ = app.ApplicationServices.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;

        if (!security.ForwardedHeadersEnabled || (security.CloudflareRanges.Count == 0 && security.TrustedProxies.Count == 0))
            return app;
        return app.UseForwardedHeaders();
    }
}
