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
    int FailureCount,
    int? AzkarAmMinutes = null,
    int? AzkarPmMinutes = null,
    DateOnly? AzkarAmLoggedOn = null,
    DateOnly? AzkarPmLoggedOn = null,
    DateTimeOffset? ScheduledTestAt = null);

/// <summary>What to change after a tick. Updates watermark/failure/status/test timestamp, or deletes the row.</summary>
public sealed record SubscriptionOutcome(
    Guid Id,
    DateTimeOffset Watermark,
    int FailureCount,
    bool Delete,
    string? LastSendStatus = null,
    DateTimeOffset? LastSendAt = null,
    bool ClearScheduledTest = false);

public interface IPushSubscriptionStore
{
    /// <summary>Rows with at least one reminder switched on (and not paused).</summary>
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

    /// <summary>Records the push provider HTTP status and optional short outcome/error after sending.</summary>
    Task CompleteClaimAsync(Guid subscriptionId, string prayerKey, DateOnly cairoDate, int? status, string? error, CancellationToken ct) =>
        Task.CompletedTask;

    /// <summary>Releases a claim when a transient failure occurred after all retries so a later tick can retry.</summary>
    Task ReleaseClaimAsync(Guid subscriptionId, string prayerKey, DateOnly cairoDate, CancellationToken ct) =>
        Task.CompletedTask;

    Task ApplyAsync(IReadOnlyList<SubscriptionOutcome> outcomes, CancellationToken ct);
}
