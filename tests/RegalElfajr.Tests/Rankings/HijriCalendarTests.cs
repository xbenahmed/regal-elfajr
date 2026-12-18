using System.Text.Json;
using RegalElfajr.Api.Domain;

namespace RegalElfajr.Tests.Rankings;

public class HijriCalendarTests
{
    private sealed record DateVector(string Date, int Offset, int Hy, int Hm, int Hd);
    private sealed record RangeVector(int Hy, int Hm, int Offset, string From, string To, int Days);
    private sealed record HijriVectors(List<DateVector> Dates, List<RangeVector> MonthRanges);

    private static readonly Lazy<HijriVectors> Vectors = new(() =>
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "hijri-vectors.json");
        using var stream = File.OpenRead(path);
        return JsonSerializer.Deserialize<HijriVectors>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
    });

    [Fact]
    public void Umalqura_table_covers_1440_to_1500_without_gaps_and_valid_lengths()
    {
        var months = HijriCalendar.Months;
        Assert.Equal((1500 - 1440 + 1) * 12, months.Count);

        for (var i = 0; i < months.Count; i++)
        {
            var m = months[i];
            var expectedHy = 1440 + i / 12;
            var expectedHm = (i % 12) + 1;
            Assert.Equal(expectedHy, m.Hy);
            Assert.Equal(expectedHm, m.Hm);
            Assert.True(m.Days is 29 or 30, $"{m.Hy}/{m.Hm} has invalid length {m.Days}");
            Assert.Equal(m.From.AddDays(m.Days - 1), m.To);

            if (i > 0)
            {
                Assert.Equal(months[i - 1].To.AddDays(1), m.From);
            }
        }
    }

    [Fact]
    public void Shared_date_and_month_range_vectors_match()
    {
        foreach (var v in Vectors.Value.Dates)
        {
            var actual = HijriCalendar.ToHijri(DateOnly.ParseExact(v.Date, "yyyy-MM-dd"), v.Offset);
            Assert.Equal(new HijriDate(v.Hy, v.Hm, v.Hd), actual);
        }

        foreach (var r in Vectors.Value.MonthRanges)
        {
            var (from, to) = HijriCalendar.MonthRange(r.Hy, r.Hm, r.Offset);
            Assert.Equal(DateOnly.ParseExact(r.From, "yyyy-MM-dd"), from);
            Assert.Equal(DateOnly.ParseExact(r.To, "yyyy-MM-dd"), to);
            Assert.Equal(r.Days, to.DayNumber - from.DayNumber + 1);
        }
    }

    [Fact]
    public void Consecutive_months_touch_across_year_boundary()
    {
        var dhuAlHijjah = HijriCalendar.MonthRange(1447, 12, 0);
        var muharram = HijriCalendar.MonthRange(1448, 1, 0);
        Assert.Equal(dhuAlHijjah.To.AddDays(1), muharram.From);

        Assert.Equal((1448, 1), HijriCalendar.Shift(1447, 12, 1));
        Assert.Equal((1447, 12), HijriCalendar.Shift(1448, 1, -1));
    }

    [Theory]
    [InlineData(1439, 12)]
    [InlineData(1501, 1)]
    [InlineData(1448, 13)]
    [InlineData(1448, 0)]
    public void Out_of_range_year_or_month_throws(int hy, int hm)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => HijriCalendar.MonthRange(hy, hm, 0));
    }

    [Fact]
    public void Out_of_range_date_throws()
    {
        var first = HijriCalendar.Months[0].From;
        var last = HijriCalendar.Months[^1].To;
        Assert.Throws<ArgumentOutOfRangeException>(() => HijriCalendar.ToHijri(first.AddDays(-1), 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => HijriCalendar.ToHijri(last.AddDays(1), 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => HijriCalendar.ToHijri(last, 1));
    }

    [Fact]
    public void MonthNames_match_client_HIJRI_MONTHS()
    {
        string[] expected =
        [
            "محرم", "صفر", "ربيع الأول", "ربيع الآخر", "جمادى الأولى", "جمادى الآخرة",
            "رجب", "شعبان", "رمضان", "شوال", "ذو القعدة", "ذو الحجة",
        ];
        Assert.Equal(expected, HijriCalendar.MonthNames);
    }
}
