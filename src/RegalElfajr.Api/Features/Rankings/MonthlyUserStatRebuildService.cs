using Microsoft.EntityFrameworkCore;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;

namespace RegalElfajr.Api.Features.Rankings;

/// <summary>Nightly job that rebuilds the current Hijri month's MonthlyUserStat rows and prunes old PushSendLog entries.</summary>
public sealed class MonthlyUserStatRebuildService(
    IServiceScopeFactory scopes,
    TimeProvider time,
    ILogger<MonthlyUserStatRebuildService> logger) : BackgroundService
{
    public const int PushSendLogRetentionDays = 2;
    public const int PruneBatchSize = 500;

    /// <summary>Deletes PushSendLog rows older than <paramref name="retentionDays"/> in batches.</summary>
    public static async Task<int> PrunePushSendLogsAsync(
        AppDbContext db,
        DateOnly todayCairo,
        int retentionDays = PushSendLogRetentionDays,
        int batchSize = PruneBatchSize,
        CancellationToken ct = default)
    {
        var cutoff = todayCairo.AddDays(-Math.Max(1, retentionDays));
        var total = 0;

        while (!ct.IsCancellationRequested)
        {
            var keys = await db.PushSendLogs.AsNoTracking()
                .Where(l => l.CairoDate < cutoff)
                .OrderBy(l => l.CairoDate)
                .Take(Math.Max(1, batchSize))
                .Select(l => new { l.SubscriptionId, l.PrayerKey, l.CairoDate })
                .ToListAsync(ct);

            if (keys.Count == 0) break;

            var deleted = 0;
            foreach (var k in keys)
            {
                deleted += await db.PushSendLogs
                    .Where(l => l.SubscriptionId == k.SubscriptionId && l.PrayerKey == k.PrayerKey && l.CairoDate == k.CairoDate)
                    .ExecuteDeleteAsync(ct);
            }

            total += deleted;
            if (keys.Count < batchSize) break;
        }

        return total;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var delay = DelayUntilNextRunCairo(time.GetUtcNow());
                await Task.Delay(delay, stoppingToken);

                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var calendar = scope.ServiceProvider.GetRequiredService<RankingCalendar>();
                    var stats = scope.ServiceProvider.GetRequiredService<MonthlyUserStatService>();
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var cur = await calendar.CurrentAsync(stoppingToken);
                    var count = await stats.RebuildMonthAsync(cur.Year, cur.Month, stoppingToken);
                    var pruned = await PrunePushSendLogsAsync(db, EgyptTime.Today(time), ct: stoppingToken);
                    logger.LogInformation("Nightly rebuild for {Hy}/{Hm}: {Count} users, pruned {Pruned} PushSendLogs", cur.Year, cur.Month, count, pruned);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(ex, "Nightly MonthlyUserStat rebuild failed");
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // shutting down
        }
    }

    private static readonly TimeZoneInfo CairoZone = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");

    private static TimeSpan DelayUntilNextRunCairo(DateTimeOffset utcNow)
    {
        var cairo = TimeZoneInfo.ConvertTime(utcNow, CairoZone);
        var nextLocal = cairo.Date.AddHours(3).AddMinutes(15);
        if (nextLocal <= cairo.DateTime) nextLocal = nextLocal.AddDays(1);
        var nextUtc = EgyptTime.ToUtc(DateOnly.FromDateTime(nextLocal), new TimeOnly(3, 15));
        var delay = nextUtc - utcNow;
        return delay < TimeSpan.FromMinutes(1) ? TimeSpan.FromMinutes(1) : delay;
    }
}
