namespace RegalElfajr.Api.Features.Rankings;

/// <summary>Periodically finalizes the previous Hijri month once its sync window closes. ExecuteAsync never throws.</summary>
public sealed class RankingFinalizerService(
    IRankingFinalizer finalizer,
    TimeProvider time,
    ILogger<RankingFinalizerService> logger) : BackgroundService
{
    public static readonly TimeSpan TickInterval = TimeSpan.FromMinutes(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        using var timer = new PeriodicTimer(TickInterval, time);
        try
        {
            do
            {
                try
                {
                    await finalizer.FinalizePreviousIfDueAsync(stoppingToken);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(ex, "Ranking finalizer tick crashed");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException)
        {
            // shutting down
        }
    }
}
