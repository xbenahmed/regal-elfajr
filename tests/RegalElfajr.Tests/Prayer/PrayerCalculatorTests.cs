using System.Text.Json;
using RegalElfajr.Api.Domain.Prayer;
using PrayerKind = RegalElfajr.Api.Domain.Prayer.Prayer;

namespace RegalElfajr.Tests.Prayer;

/// <summary>Parity of the C# port with adhan-js 4.4.6 (Egyptian method, Shafi madhab), to the minute.</summary>
public class PrayerCalculatorTests
{
    private sealed record FixtureRow(string Governorate, string Date, Dictionary<string, DateTimeOffset> Utc);

    private static readonly Lazy<List<FixtureRow>> Rows = new(() =>
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "prayer-times.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var list = new List<FixtureRow>();
        foreach (var r in doc.RootElement.GetProperty("rows").EnumerateArray())
        {
            var utc = new Dictionary<string, DateTimeOffset>();
            foreach (var p in r.GetProperty("utc").EnumerateObject())
                utc[p.Name] = DateTimeOffset.Parse(p.Value.GetString()!, null, System.Globalization.DateTimeStyles.AssumeUniversal);
            list.Add(new FixtureRow(r.GetProperty("governorate").GetString()!, r.GetProperty("date").GetString()!, utc));
        }
        return list;
    });

    [Fact]
    public void Fixture_covers_every_governorate_and_the_dst_days()
    {
        Assert.Equal(27, Governorates.All.Count);
        Assert.Equal(Governorates.All.Select(g => g.Id).Order(), Rows.Value.Select(r => r.Governorate).Distinct().Order());
        var dates = Rows.Value.Select(r => r.Date).ToHashSet();
        foreach (var d in new[] { "2026-04-23", "2026-04-24", "2026-10-30", "2026-10-31", "2028-02-29" })
            Assert.Contains(d, dates);
    }

    [Fact]
    public void Every_fixture_row_matches_adhan_js_to_the_minute()
    {
        var failures = new List<string>();
        foreach (var row in Rows.Value)
        {
            var g = Governorates.Find(row.Governorate)!;
            var day = PrayerCalculator.Compute(DateOnly.Parse(row.Date), g.Lat, g.Lng);
            foreach (var (key, expected) in row.Utc)
            {
                var actual = key switch
                {
                    "fajr" => day.Fajr, "sunrise" => day.Sunrise, "dhuhr" => day.Dhuhr,
                    "asr" => day.Asr, "maghrib" => day.Maghrib, "isha" => day.Isha,
                    _ => throw new InvalidOperationException(key),
                };
                if (actual != expected) failures.Add($"{row.Governorate} {row.Date} {key}: expected {expected:O} got {actual:O}");
            }
        }
        Assert.True(failures.Count == 0, $"{failures.Count} mismatches, first: {string.Join(" | ", failures.Take(5))}");
    }

    [Fact]
    public void Cairo_vector_2026_12_15()
    {
        var g = Governorates.Find("cairo")!;
        var day = PrayerCalculator.Compute(new DateOnly(2026, 12, 15), g.Lat, g.Lng);
        var cairo = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");
        string Local(DateTimeOffset t) => TimeZoneInfo.ConvertTime(t, cairo).ToString("HH:mm");
        Assert.Equal("05:11", Local(day.Fajr));
        Assert.Equal("06:43", Local(day.Sunrise));
        Assert.Equal("11:51", Local(day.Dhuhr));
        Assert.Equal("14:38", Local(day.Asr));
        Assert.Equal("16:57", Local(day.Maghrib));
        Assert.Equal("18:20", Local(day.Isha));
    }

    [Fact]
    public void At_returns_each_prayer()
    {
        var day = PrayerCalculator.Compute(new DateOnly(2026, 12, 15), 30.0444, 31.2357);
        Assert.Equal(day.Fajr, day.At(PrayerKind.Fajr));
        Assert.Equal(day.Dhuhr, day.At(PrayerKind.Dhuhr));
        Assert.Equal(day.Asr, day.At(PrayerKind.Asr));
        Assert.Equal(day.Maghrib, day.At(PrayerKind.Maghrib));
        Assert.Equal(day.Isha, day.At(PrayerKind.Isha));
    }
}
