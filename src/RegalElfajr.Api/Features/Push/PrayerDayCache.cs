using System.Collections.Concurrent;
using RegalElfajr.Api.Domain.Prayer;

namespace RegalElfajr.Api.Features.Push;

/// <summary>Computes prayer times once per (governorate, date) and drops entries older than three days.</summary>
public sealed class PrayerDayCache(Func<string, DateOnly, PrayerDay>? compute = null)
{
    private readonly ConcurrentDictionary<(string, DateOnly), PrayerDay> _days = new();
    private readonly Func<string, DateOnly, PrayerDay> _compute = compute ?? Default;

    private static PrayerDay Default(string governorate, DateOnly date)
    {
        var g = Governorates.Find(governorate) ?? throw new ArgumentException("Unknown governorate", nameof(governorate));
        return PrayerCalculator.Compute(date, g.Lat, g.Lng);
    }

    public PrayerDay Get(string governorate, DateOnly date) =>
        _days.GetOrAdd((governorate, date), key => _compute(key.Item1, key.Item2));

    /// <summary>Removes entries more than three days before <paramref name="today"/>.</summary>
    public void Trim(DateOnly today)
    {
        foreach (var key in _days.Keys)
            if (key.Item2.DayNumber < today.DayNumber - 3) _days.TryRemove(key, out _);
    }
}
