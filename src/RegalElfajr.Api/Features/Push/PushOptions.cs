namespace RegalElfajr.Api.Features.Push;

/// <summary>Binds the <c>Push</c> configuration section. Keys live in user-secrets / environment variables only.</summary>
public sealed class PushOptions
{
    public const string Section = "Push";

    public static readonly IReadOnlyList<string> DefaultAllowedHosts =
    [
        "fcm.googleapis.com",
        ".push.services.mozilla.com",
        ".notify.windows.com",
        "web.push.apple.com",
        ".push.apple.com",
    ];

    public string PublicKey { get; set; } = string.Empty;
    public string PrivateKey { get; set; } = string.Empty;

    /// <summary>VAPID contact: must start with <c>mailto:</c> or <c>https:</c>.</summary>
    public string Subject { get; set; } = string.Empty;

    /// <summary>Shared secret for <c>POST /api/push/dispatch</c> (<c>X-Dispatch-Key</c>). Empty disables the external endpoint (404).</summary>
    public string DispatchKey { get; set; } = string.Empty;

    /// <summary>Optional path for a small rolling warning/error log file (no PII/endpoints), useful on IIS hosts with stdout disabled.</summary>
    public string? DiagnosticLogPath { get; set; }

    /// <summary>Exact hosts, or suffixes when the entry starts with a dot.</summary>
    public List<string> AllowedHosts { get; set; } = [.. DefaultAllowedHosts];

    public int GraceMinutes { get; set; } = 10;
    public int TickSeconds { get; set; } = 30;
    public int MaxConcurrency { get; set; } = 8;
    public int MaxConsecutiveFailures { get; set; } = 5;
    public int BatchSize { get; set; } = 500;
    /// <summary>Spreads pre-prayer reminders BEFORE scheduled time (never late); post-Fajr reminder spreads AFTER.</summary>
    public int SpreadMinutes { get; set; } = 3;
    public int MaxRetries { get; set; } = 2;
    public int RetryBaseDelayMs { get; set; } = 200;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(PublicKey) && !string.IsNullOrWhiteSpace(PrivateKey) &&
        (Subject.StartsWith("mailto:", StringComparison.Ordinal) || Subject.StartsWith("https:", StringComparison.Ordinal));
}
