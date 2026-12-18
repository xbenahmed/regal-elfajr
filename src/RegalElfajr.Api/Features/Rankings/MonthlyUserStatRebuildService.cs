using RegalElfajr.Api.Domain;

namespace RegalElfajr.Api.Features.Rankings;

/// <summary>Nightly job that rebuilds the current Hijri month's MonthlyUserStat rows from raw DailyLog.</summary>
public sealed class MonthlyUserStatRebuildService(
    IServiceScopeFactory scopes,
    TimeProvider time,
    ILogger<MonthlyUserStatRebuildService> logger) : BackgroundService
{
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
                    var cur = await calendar.CurrentAsync(stoppingToken);
                    var count = await stats.RebuildMonthAsync(cur.Year, cur.Month, stoppingToken);
                    logger.LogInformation("Nightly MonthlyUserStat rebuild for {Hy}/{Hm}: {Count} users", cur.Year, cur.Month, count);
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
