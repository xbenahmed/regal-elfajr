using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Features.Push;

namespace RegalElfajr.Api.Features.Messages;

/// <summary>
/// Sends the generic «you have a new message» push to subscriptions linked to an account. Never the message text
/// (lock screens are public) and never to anonymous guest subscriptions. A Gone result deletes the row;
/// reminder watermarks are not touched.
/// </summary>
public sealed class MessagePushDispatcher(AppDbContext db, IPushSender sender, IOptions<PushOptions> options, ILogger<MessagePushDispatcher> log)
{
    public const string Tag = "msg";
    public const string Url = "/messages";
    public static readonly ReminderCopy.Text Copy = new("رسالة جديدة", "عندك رسالة جديدة في «رجال الفجر».");

    public async Task<int> DispatchAsync(MessagePushJob job, CancellationToken ct)
    {
        if (!options.Value.IsConfigured) return 0;
        var query = db.PushSubscriptions.Where(s => s.UserId != null);
        if (job.UserIds is { } ids) query = query.Where(s => ids.Contains(s.UserId!.Value));
        var targets = await query.Select(s => new { s.Id, s.Endpoint, s.P256dh, s.Auth }).ToListAsync(ct);

        var payload = PushPayload.Build(Copy, Tag, Url);
        var message = new PushMessage(payload, TimeSpan.FromHours(6), Tag);
        var sent = 0;
        var gone = new List<Guid>();
        foreach (var t in targets)
        {
            try
            {
                var result = await sender.SendAsync(new PushTarget(t.Endpoint, t.P256dh, t.Auth), message, ct);
                if (result.Status == PushSendStatus.Sent) sent++;
                else if (result.Status == PushSendStatus.Gone) gone.Add(t.Id);
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                log.LogWarning(e, "A message push threw; continuing");
            }
        }
        if (gone.Count > 0) await db.PushSubscriptions.Where(s => gone.Contains(s.Id)).ExecuteDeleteAsync(ct);
        return sent;
    }
}

/// <summary>Drains the queue. ExecuteAsync never throws (that would stop the host).</summary>
public sealed class MessagePushService(MessagePushQueue queue, IServiceScopeFactory scopes, ILogger<MessagePushService> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var job in queue.Reader.ReadAllAsync(stoppingToken))
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<MessagePushDispatcher>().DispatchAsync(job, stoppingToken);
                }
                catch (Exception e) when (!stoppingToken.IsCancellationRequested)
                {
                    log.LogError(e, "Message push job failed");
                }
            }
        }
        catch (OperationCanceledException)
        {
            // shutting down
        }
    }
}
