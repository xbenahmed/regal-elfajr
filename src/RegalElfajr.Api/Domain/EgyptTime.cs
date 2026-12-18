using RegalElfajr.Api.Features.Push;

namespace RegalElfajr.Api.Domain;

/// <summary>"Today" on the server is the Africa/Cairo date (M3 is Egypt only).</summary>
public static class EgyptTime
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById(PushEndpointValidator.DefaultTimeZone);

    public static DateOnly Today(TimeProvider time) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), Zone).DateTime);

    /// <summary>Converts a local Africa/Cairo date and wall-clock time to UTC (DST-aware).</summary>
    public static DateTimeOffset ToUtc(DateOnly date, TimeOnly time)
    {
        var local = date.ToDateTime(time, DateTimeKind.Unspecified);
        var offset = Zone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset).ToUniversalTime();
    }
}
