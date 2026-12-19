using Microsoft.Extensions.Options;

namespace RegalElfajr.Api.Features.Push;

/// <summary>Runs <see cref="PushDispatcher"/> every few seconds. ExecuteAsync never throws (it would stop the host).</summary>
public sealed class PushReminderService(
    IServiceScopeFactory scopes,
    PushTickCoordinator coordinator,
    IOptions<PushOptions> options,
    ILogger<PushReminderService> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var o = options.Value;
        if (!o.IsConfigured)
        {
            log.LogWarning("Push disabled: Push:PublicKey / PrivateKey / Subject are not set");
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(5, o.TickSeconds)));
        try
        {
            do
            {
                try
                {
                    await coordinator.RunExclusiveAsync(async ct =>
                    {
                        await using var scope = scopes.CreateAsyncScope();
                        return await scope.ServiceProvider.GetRequiredService<PushDispatcher>().TickAsync(ct);
                    }, stoppingToken);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    log.LogError(ex, "Push tick crashed");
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
