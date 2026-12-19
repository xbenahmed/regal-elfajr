using Microsoft.Extensions.Logging;

namespace RegalElfajr.Api.Features.Push;

/// <summary>Serializes push ticks so the background timer and <c>POST /api/push/dispatch</c> never overlap.</summary>
public sealed class PushTickCoordinator
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<(bool Ran, int Sent)> RunExclusiveAsync(Func<CancellationToken, Task<int>> tick, CancellationToken ct)
    {
        if (!await _gate.WaitAsync(0, ct))
        {
            return (false, 0);
        }
        try
        {
            return (true, await tick(ct));
        }
        finally
        {
            _gate.Release();
        }
    }
}

/// <summary>Coarse browser/platform label extracted from User-Agent (no full UA or personal data stored).</summary>
public static class DeviceHintParser
{
    public static string? Parse(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent)) return null;
        var platform = userAgent.Contains("Android", StringComparison.OrdinalIgnoreCase) ? "Android"
            : userAgent.Contains("iPhone", StringComparison.OrdinalIgnoreCase) ? "iPhone"
            : userAgent.Contains("iPad", StringComparison.OrdinalIgnoreCase) ? "iPad"
            : userAgent.Contains("Windows", StringComparison.OrdinalIgnoreCase) ? "Windows"
            : userAgent.Contains("Macintosh", StringComparison.OrdinalIgnoreCase) ? "macOS"
            : userAgent.Contains("Linux", StringComparison.OrdinalIgnoreCase) ? "Linux"
            : "Other";

        string browser;
        if (TryExtractMajor(userAgent, "EdgA/", out var v) || TryExtractMajor(userAgent, "EdgiOS/", out v) || TryExtractMajor(userAgent, "Edg/", out v))
            browser = $"Edge {v}";
        else if (TryExtractMajor(userAgent, "CriOS/", out v) || TryExtractMajor(userAgent, "Chrome/", out v))
            browser = $"Chrome {v}";
        else if (TryExtractMajor(userAgent, "FxiOS/", out v) || TryExtractMajor(userAgent, "Firefox/", out v))
            browser = $"Firefox {v}";
        else if (userAgent.Contains("Safari/", StringComparison.OrdinalIgnoreCase) && TryExtractMajor(userAgent, "Version/", out v))
            browser = $"Safari {v}";
        else
            browser = "Browser";

        var hint = $"{platform} {browser}";
        return hint.Length > 48 ? hint[..48] : hint;
    }

    public static string PushHostLabel(string endpoint)
    {
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)) return "other";
        var host = uri.IdnHost.ToLowerInvariant();
        if (host.Contains("fcm.googleapis.com")) return "fcm";
        if (host.Contains("apple.com")) return "apple";
        if (host.Contains("mozilla.com")) return "mozilla";
        if (host.Contains("windows.com")) return "windows";
        return "other";
    }

    private static bool TryExtractMajor(string ua, string token, out string major)
    {
        major = string.Empty;
        var idx = ua.IndexOf(token, StringComparison.OrdinalIgnoreCase);
        if (idx < 0) return false;
        var start = idx + token.Length;
        var end = start;
        while (end < ua.Length && char.IsAsciiDigit(ua[end])) end++;
        if (end == start) return false;
        major = ua[start..end];
        return true;
    }
}

/// <summary>Minimal rolling file logger for warning/error push diagnostics on hosts with stdout disabled.</summary>
public sealed class RollingFileLoggerProvider(string filePath, long maxBytes = 1024 * 1024) : ILoggerProvider
{
    private readonly object _lock = new();

    public ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName);

    public void Dispose() { }

    internal void Write(LogLevel level, string category, string message, Exception? ex)
    {
        if (level < LogLevel.Warning) return;
        // Focus on push diagnostics and unhandled server failures to keep the log compact and PII-free.
        if (!category.StartsWith("RegalElfajr.Api.Features.Push", StringComparison.Ordinal)
            && !category.StartsWith("RegalElfajr.Security", StringComparison.Ordinal)
            && level < LogLevel.Error)
        {
            return;
        }
        var line = $"{DateTimeOffset.UtcNow:O} [{level}] {category}: {message}{(ex is null ? "" : $" | {ex.GetType().Name}: {ex.Message}")}{Environment.NewLine}";
        lock (_lock)
        {
            try
            {
                var dir = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                if (File.Exists(filePath) && new FileInfo(filePath).Length >= maxBytes)
                {
                    var backup = filePath + ".1";
                    if (File.Exists(backup)) File.Delete(backup);
                    File.Move(filePath, backup);
                }
                File.AppendAllText(filePath, line);
            }
            catch
            {
                // Never crash request handling if diagnostic log path is unwritable.
            }
        }
    }

    private sealed class FileLogger(RollingFileLoggerProvider owner, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel)) owner.Write(logLevel, category, formatter(state, exception), exception);
        }
    }
}
