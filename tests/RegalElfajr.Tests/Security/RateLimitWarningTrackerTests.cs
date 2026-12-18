using System.Collections.Concurrent;
using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using RegalElfajr.Api.Features.Security;
using RegalElfajr.Tests.Support;

namespace RegalElfajr.Tests.Security;

public class RateLimitWarningTrackerTests
{
    [Fact]
    public void Logs_once_per_ip_per_five_minutes_when_429s_repeat_and_strips_query_strings()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero));
        var tracker = new RateLimitWarningTracker(time);

        Assert.False(tracker.TryRecord("203.0.113.10", "/api/auth/login?email=secret@x.com", out var c1, out var ip, out var ep));
        Assert.Equal(1, c1);

        Assert.True(tracker.TryRecord("203.0.113.10", "/api/auth/login?email=secret@x.com", out var c2, out ip, out ep));
        Assert.Equal(2, c2);
        Assert.Equal("203.0.113.10", ip);
        Assert.Equal("/api/auth/login", ep);

        // Further rejections in the same 5-minute window stay silent for this IP.
        for (var i = 0; i < 10; i++)
            Assert.False(tracker.TryRecord("203.0.113.10", "/api/sync", out _, out _, out _));

        // Another IP gets its own independent window.
        Assert.False(tracker.TryRecord("203.0.113.20", "/api/sync", out _, out _, out _));
        Assert.True(tracker.TryRecord("203.0.113.20", "/api/sync", out var b2, out _, out _));
        Assert.Equal(2, b2);

        // Advancing 5 minutes resets the window for repeated rejections.
        time.Advance(TimeSpan.FromMinutes(5));
        Assert.False(tracker.TryRecord("203.0.113.10", "/api/sync", out var after1, out _, out _));
        Assert.Equal(1, after1);
        Assert.True(tracker.TryRecord("203.0.113.10", "/api/sync", out var after2, out _, out _));
        Assert.Equal(2, after2);
    }

    [Fact]
    public async Task Repeated_http_429s_emit_exactly_one_warning_log_with_ip_endpoint_and_count()
    {
        var sink = new WarningSinkProvider();
        using var factory = new ApiFactory(useSqlite: false, probes: true, config: new()
        {
            ["Security:RateLimits:login:PermitLimit"] = "1",
            ["Security:RateLimits:login:WindowSeconds"] = "60",
        });
        factory.Services.GetRequiredService<ILoggerFactory>().AddProvider(sink);

        using var client = factory.CreateApiClient();
        client.DefaultRequestHeaders.Add("X-Test-Remote-Ip", "198.51.100.77");

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/_probe/login", null)).StatusCode);
        for (var i = 0; i < 4; i++)
            Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsync("/api/_probe/login?token=secret", null)).StatusCode);

        var warning = Assert.Single(sink.Warnings);
        Assert.Contains("198.51.100.77", warning, StringComparison.Ordinal);
        Assert.Contains("/api/_probe/login", warning, StringComparison.Ordinal);
        Assert.Contains("2", warning, StringComparison.Ordinal);
        Assert.DoesNotContain("token=secret", warning, StringComparison.Ordinal);
    }

    private sealed class WarningSinkProvider : ILoggerProvider
    {
        public ConcurrentQueue<string> Warnings { get; } = new();
        public ILogger CreateLogger(string categoryName) => new SinkLogger(Warnings);
        public void Dispose() { }

        private sealed class SinkLogger(ConcurrentQueue<string> warnings) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                if (logLevel == LogLevel.Warning) warnings.Enqueue(formatter(state, exception));
            }
        }
    }
}
