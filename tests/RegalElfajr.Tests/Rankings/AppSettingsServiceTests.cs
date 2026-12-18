using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Rankings;
using RegalElfajr.Tests.Support;

namespace RegalElfajr.Tests.Rankings;

public class AppSettingsServiceTests
{
    private sealed class ListLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Entries.Add((logLevel, formatter(state, exception)));
    }

    [Fact]
    public async Task Missing_row_defaults_to_zero_and_set_updates_cache()
    {
        using var factory = new ApiFactory();
        factory.EnsureDatabase();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var cache = new MemoryCache(new MemoryCacheOptions());
        var logger = new ListLogger<AppSettingsService>();
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero));
        var service = new AppSettingsService(db, cache, time, logger);

        Assert.Equal(0, await service.GetHijriOffsetAsync());

        await service.SetHijriOffsetAsync(1);
        Assert.Equal(1, await service.GetHijriOffsetAsync());

        // New service instance sharing DB sees persisted value.
        var fresh = new AppSettingsService(db, new MemoryCache(new MemoryCacheOptions()), time, logger);
        Assert.Equal(1, await fresh.GetHijriOffsetAsync());
    }

    [Fact]
    public async Task Garbage_stored_value_returns_zero_and_logs_warning()
    {
        using var factory = new ApiFactory();
        factory.EnsureDatabase();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.AppSettings.Add(new AppSetting { Key = AppSettingKeys.HijriOffset, Value = "bogus", UpdatedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();

        var logger = new ListLogger<AppSettingsService>();
        var service = new AppSettingsService(db, new MemoryCache(new MemoryCacheOptions()), TimeProvider.System, logger);
        Assert.Equal(0, await service.GetHijriOffsetAsync());
        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Warning);
    }

    [Fact]
    public async Task RankingCalendar_flips_status_at_finalizesAt_and_clamps_after_finalized_month()
    {
        using var factory = new ApiFactory();
        factory.EnsureDatabase();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var settings = new AppSettingsService(db, new MemoryCache(new MemoryCacheOptions()), TimeProvider.System, new ListLogger<AppSettingsService>());

        // Rajab 1448 at offset 0: 2026-12-10 .. 2027-01-08. FinalizesAt = 2027-01-10 00:30 Cairo (UTC+2 => 2027-01-09 22:30 UTC).
        var beforeCutoff = new FakeTimeProvider(new DateTimeOffset(2027, 1, 9, 22, 29, 0, TimeSpan.Zero));
        var calLogger = new ListLogger<RankingCalendar>();
        var calBefore = new RankingCalendar(db, settings, beforeCutoff, calLogger);
        var infoBefore = await calBefore.GetMonthAsync(1448, 7);
        Assert.Equal("closing", infoBefore.Status);
        Assert.Equal(new DateTimeOffset(2027, 1, 9, 22, 30, 0, TimeSpan.Zero), infoBefore.FinalizesAt);

        // Finalize Rajab with ToDate = 2027-01-08, then change offset to +1.
        // Sha'ban (1448/8) normal start at +1 would be 2027-01-08, which would overlap Rajab! Clamp moves it to 2027-01-09.
        db.RankingMonths.Add(new RankingMonth
        {
            HijriYear = 1448,
            HijriMonth = 7,
            FromDate = new DateOnly(2026, 12, 10),
            ToDate = new DateOnly(2027, 1, 8),
            HijriOffset = 0,
            FinalizedAt = new DateTimeOffset(2027, 1, 9, 22, 30, 0, TimeSpan.Zero),
            RankedUsers = 0,
        });
        await db.SaveChangesAsync();
        await settings.SetHijriOffsetAsync(1);

        var afterCutoff = new FakeTimeProvider(new DateTimeOffset(2027, 1, 10, 12, 0, 0, TimeSpan.Zero));
        var calAfter = new RankingCalendar(db, settings, afterCutoff, calLogger);
        var rajab = await calAfter.GetMonthAsync(1448, 7);
        Assert.Equal("final", rajab.Status);

        var shaban = await calAfter.GetMonthAsync(1448, 8);
        Assert.Equal("live", shaban.Status);
        Assert.Equal(new DateOnly(2027, 1, 9), shaban.From);

        // Out-of-range dates/months throw and log an Error instead of falling back silently.
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => calAfter.GetMonthAsync(1501, 1));
        Assert.Contains(calLogger.Entries, e => e.Level == LogLevel.Error);
    }
}
