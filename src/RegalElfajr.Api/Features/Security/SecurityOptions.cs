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

    /// <summary>Emergency lever: send the CSP as Content-Security-Policy-Report-Only.</summary>
    public bool CspReportOnly { get; set; }

    /// <summary>Per-policy overrides of the rate limits, keyed by policy name.</summary>
    public Dictionary<string, RateLimitRule> RateLimits { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
