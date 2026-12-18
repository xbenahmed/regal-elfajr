using RegalElfajr.Api.Domain.Prayer;

namespace RegalElfajr.Api.Features.Push;

/// <summary>A row the scheduler needs (a projection, never the entity).</summary>
public sealed record ActiveSubscription(
    Guid Id,
    PushTarget Target,
    string Governorate,
    string TimeZone,
    string Digits,
    IReadOnlyDictionary<Prayer, int> Minutes,
    bool FajrLogReminder,
    DateOnly? FajrLoggedOn,
    DateTimeOffset LastReminderAt,
    int FailureCount);

/// <summary>What to change after a tick. Only the watermark and failure count are ever written; or the row is deleted.</summary>
public sealed record SubscriptionOutcome(Guid Id, DateTimeOffset Watermark, int FailureCount, bool Delete);

public interface IPushSubscriptionStore
{
    /// <summary>Rows with at least one reminder switched on.</summary>
    Task<IReadOnlyList<ActiveSubscription>> LoadActiveAsync(CancellationToken ct);

    /// <summary>Keyset-paginated batch of active subscriptions ordered by Id (keeps RAM bounded at scale).</summary>
    async Task<IReadOnlyList<ActiveSubscription>> LoadBatchAsync(Guid? afterId, int take, CancellationToken ct)
    {
        var all = await LoadActiveAsync(ct);
        return all
            .Where(s => afterId is null || s.Id.CompareTo(afterId.Value) > 0)
            .OrderBy(s => s.Id)
            .Take(take)
            .ToList();
    }

    /// <summary>Claims (subscriptionId, prayerKey, cairoDate) for sending. Returns false if already sent/claimed.</summary>
    Task<bool> TryClaimSendAsync(Guid subscriptionId, string prayerKey, DateOnly cairoDate, DateTimeOffset now, CancellationToken ct) =>
        Task.FromResult(true);

    /// <summary>Releases a claim when a transient failure occurred after all retries so a later tick can retry.</summary>
    Task ReleaseClaimAsync(Guid subscriptionId, string prayerKey, DateOnly cairoDate, CancellationToken ct) =>
        Task.CompletedTask;

    Task ApplyAsync(IReadOnlyList<SubscriptionOutcome> outcomes, CancellationToken ct);
}
