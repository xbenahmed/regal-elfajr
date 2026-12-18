using System.Text.Json;

namespace RegalElfajr.Api.Domain;

/// <summary>One date in the Umm al-Qura Hijri calendar.</summary>
public readonly record struct HijriDate(int Year, int Month, int Day);

/// <summary>One month entry from the shared <c>src/shared/umalqura.json</c> lookup table.</summary>
public readonly record struct HijriMonthEntry(int Hy, int Hm, DateOnly From, DateOnly To, int Days);

/// <summary>
/// Pure Umm al-Qura Hijri calendar backed by the shared embedded <c>src/shared/umalqura.json</c> table
/// (1440–1500 AH), matching <c>core/hijri.service.ts</c> on every date.
/// Offset semantics: <c>ToHijri(date, offset) = Table(date + offset days)</c>.
/// </summary>
public static class HijriCalendar
{
    public const int MinYear = 1440;
    public const int MaxYear = 1500;

    private sealed record RawTable(int MinYear, int MaxYear, List<RawMonth> Months);
    private sealed record RawMonth(int Hy, int Hm, string From, int Days);

    private static readonly Lazy<HijriMonthEntry[]> Table = new(Load);

    public static readonly string[] MonthNames =
    [
        "محرم", "صفر", "ربيع الأول", "ربيع الآخر", "جمادى الأولى", "جمادى الآخرة",
        "رجب", "شعبان", "رمضان", "شوال", "ذو القعدة", "ذو الحجة",
    ];

    /// <summary>All loaded months from <c>umalqura.json</c> in chronological order (1440/1..1500/12).</summary>
    public static IReadOnlyList<HijriMonthEntry> Months => Table.Value;

    public static HijriDate ToHijri(DateOnly date, int offset = 0)
    {
        var months = Table.Value;
        var shifted = date.AddDays(offset);
        var first = months[0].From;
        var last = months[^1].To;
        if (shifted < first || shifted > last)
        {
            throw new ArgumentOutOfRangeException(
                nameof(date),
                date,
                $"Date {shifted:yyyy-MM-dd} (offset {offset}) is outside umalqura.json ({first:yyyy-MM-dd}..{last:yyyy-MM-dd}, {MinYear}-{MaxYear} AH).");
        }

        // Binary search on monotonically increasing From dates.
        var lo = 0;
        var hi = months.Length - 1;
        while (lo <= hi)
        {
            var mid = lo + (hi - lo) / 2;
            var entry = months[mid];
            if (shifted < entry.From)
            {
                hi = mid - 1;
            }
            else if (shifted > entry.To)
            {
                lo = mid + 1;
            }
            else
            {
                return new HijriDate(entry.Hy, entry.Hm, shifted.DayNumber - entry.From.DayNumber + 1);
            }
        }

        throw new InvalidOperationException($"umalqura.json has a gap covering {shifted:yyyy-MM-dd}.");
    }

    public static (DateOnly From, DateOnly To) MonthRange(int hy, int hm, int offset = 0)
    {
        ValidateMonth(hy, hm);
        var entry = Table.Value[(hy - MinYear) * 12 + (hm - 1)];
        var from = entry.From.AddDays(-offset);
        return (from, from.AddDays(entry.Days - 1));
    }

    public static (int Hy, int Hm) Shift(int hy, int hm, int by)
    {
        ValidateMonth(hy, hm);
        var total = hy * 12 + (hm - 1) + by;
        var nextYear = Math.DivRem(total, 12, out var rem);
        if (rem < 0)
        {
            nextYear--;
            rem += 12;
        }
        var nextMonth = rem + 1;
        ValidateMonth(nextYear, nextMonth);
        return (nextYear, nextMonth);
    }

    public static void ValidateMonth(int hy, int hm)
    {
        if (hy < MinYear || hy > MaxYear)
        {
            throw new ArgumentOutOfRangeException(nameof(hy), hy, $"Hijri year must be between {MinYear} and {MaxYear} (umalqura.json range).");
        }
        if (hm < 1 || hm > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(hm), hm, "Hijri month must be between 1 and 12.");
        }
    }

    private static HijriMonthEntry[] Load()
    {
        using var stream = typeof(HijriCalendar).Assembly.GetManifestResourceStream("RegalElfajr.umalqura.json")
            ?? throw new InvalidOperationException("Embedded resource RegalElfajr.umalqura.json is missing.");
        var raw = JsonSerializer.Deserialize<RawTable>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web))
            ?? throw new InvalidOperationException("umalqura.json is empty.");
        if (raw.MinYear != MinYear || raw.MaxYear != MaxYear || raw.Months.Count != (MaxYear - MinYear + 1) * 12)
        {
            throw new InvalidOperationException(
                $"umalqura.json header/count mismatch: expected {MinYear}-{MaxYear} ({(MaxYear - MinYear + 1) * 12} months), found {raw.MinYear}-{raw.MaxYear} ({raw.Months.Count} months).");
        }

        var entries = new HijriMonthEntry[raw.Months.Count];
        for (var i = 0; i < raw.Months.Count; i++)
        {
            var m = raw.Months[i];
            var from = DateOnly.ParseExact(m.From, "yyyy-MM-dd");
            entries[i] = new HijriMonthEntry(m.Hy, m.Hm, from, from.AddDays(m.Days - 1), m.Days);
        }
        return entries;
    }
}
