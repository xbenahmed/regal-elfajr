namespace RegalElfajr.Api.Features.Security;

/// <summary>One rate-limit override (<c>Security:RateLimits:&lt;policy&gt;</c>). Null keeps the default.</summary>
public sealed class RateLimitRule
{
    public int? PermitLimit { get; set; }
    public int? WindowSeconds { get; set; }
}

/// <summary>Global API concurrency limit (<c>Security:Concurrency</c>) to shed load with 503 before hitting RAM caps.</summary>
public sealed class ConcurrencyOptions
{
    public int PermitLimit { get; set; } = 150;
    public int QueueLimit { get; set; } = 0;
    public int RetryAfterSeconds { get; set; } = 2;
}

/// <summary>Binds the <c>Security</c> configuration section.</summary>
public sealed class SecurityOptions
{
    public const string Section = "Security";

    /// <summary>Emergency lever: send the CSP as Content-Security-Policy-Report-Only.</summary>
    public bool CspReportOnly { get; set; }

    /// <summary>Per-policy overrides of the rate limits, keyed by policy name.</summary>
    public Dictionary<string, RateLimitRule> RateLimits { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Global in-flight API concurrency cap (excludes /api/health).</summary>
    public ConcurrencyOptions Concurrency { get; set; } = new();
}
