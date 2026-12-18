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

    Task ApplyAsync(IReadOnlyList<SubscriptionOutcome> outcomes, CancellationToken ct);
}
