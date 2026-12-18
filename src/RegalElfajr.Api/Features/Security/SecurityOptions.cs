namespace RegalElfajr.Api.Features.Security;

/// <summary>One rate-limit override (<c>Security:RateLimits:&lt;policy&gt;</c>). Null keeps the default.</summary>
public sealed class RateLimitRule
{
    public int? PermitLimit { get; set; }
    public int? WindowSeconds { get; set; }
}

/// <summary>Binds the <c>Security</c> configuration section.</summary>
public sealed class SecurityOptions
{
    public const string Section = "Security";

    /// <summary>Master switch for reading CF-Connecting-IP. An empty array in an override file cannot clear the base list, hence the flag.</summary>
    public bool ForwardedHeadersEnabled { get; set; } = true;

    /// <summary>Informational: where the Cloudflare ranges were copied from.</summary>
    public string CloudflareRangesSource { get; set; } = string.Empty;

    /// <summary>Cloudflare edge CIDR ranges: the only senders whose CF-Connecting-IP is believed.</summary>
    public List<string> CloudflareRanges { get; set; } = [];

    /// <summary>Extra trusted proxies (e.g. 127.0.0.1 and ::1 when a Cloudflare Tunnel runs on the same machine).</summary>
    public List<string> TrustedProxies { get; set; } = [];

    /// <summary>Emergency lever: send the CSP as Content-Security-Policy-Report-Only.</summary>
    public bool CspReportOnly { get; set; }

    /// <summary>Per-policy overrides of the rate limits, keyed by policy name.</summary>
    public Dictionary<string, RateLimitRule> RateLimits { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
