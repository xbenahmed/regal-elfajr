using Microsoft.EntityFrameworkCore;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;

namespace RegalElfajr.Api.Features.Rankings;

/// <summary>Resolved Hijri month window and lifecycle status for ranking queries and finalization.</summary>
public sealed record RankingMonthInfo(
    int Hy,
    int Hm,
    DateOnly From,
    DateOnly To,
    int Offset,
    string Status,
    DateTimeOffset FinalizesAt,
    DateTimeOffset? FinalizedAt)
{
    public MonthDto ToDto() => new()
    {
        Hy = Hy,
        Hm = Hm,
        From = From,
        To = To,
        Status = Status,
        FinalizesAt = FinalizesAt,
        FinalizedAt = FinalizedAt,
    };
}

/// <summary>Computes Hijri month windows with finalized-month clamping and current/previous availability.</summary>
public sealed class RankingCalendar(
    AppDbContext db,
    AppSettingsService settings,
    TimeProvider time,
    ILogger<RankingCalendar> logger)
{
    public async Task<HijriDate> CurrentAsync(CancellationToken ct = default)
    {
        var offset = await settings.GetHijriOffsetAsync(ct);
        return RunHijri(() => HijriCalendar.ToHijri(EgyptTime.Today(time), offset));
    }

    public static DateTimeOffset FinalizesAt(DateOnly to) =>
        EgyptTime.ToUtc(to.AddDays(2), new TimeOnly(0, 30));

    public async Task<RankingMonthInfo> GetMonthAsync(int hy, int hm, CancellationToken ct = default)
    {
        RunHijri(() => { HijriCalendar.ValidateMonth(hy, hm); return true; });
        var stored = await db.RankingMonths.AsNoTracking()
            .FirstOrDefaultAsync(m => m.HijriYear == hy && m.HijriMonth == hm, ct);
        if (stored is not null)
        {
            return new RankingMonthInfo(
                hy,
                hm,
                stored.FromDate,
                stored.ToDate,
                stored.HijriOffset,
                "final",
                FinalizesAt(stored.ToDate),
                stored.FinalizedAt);
        }

        var offset = await settings.GetHijriOffsetAsync(ct);
        var (from, to) = RunHijri(() => HijriCalendar.MonthRange(hy, hm, offset));

        if (hy > HijriCalendar.MinYear || hm > 1)
        {
            var (prevHy, prevHm) = RunHijri(() => HijriCalendar.Shift(hy, hm, -1));
            var prev = await db.RankingMonths.AsNoTracking()
                .FirstOrDefaultAsync(m => m.HijriYear == prevHy && m.HijriMonth == prevHm, ct);
            if (prev is not null && from <= prev.ToDate)
            {
                from = prev.ToDate.AddDays(1);
            }
        }

        var today = EgyptTime.Today(time);
        var status = today > to ? "closing" : "live";
        return new RankingMonthInfo(hy, hm, from, to, offset, status, FinalizesAt(to), null);
    }

    /// <summary>
    /// Validates and resolves <paramref name="hy"/>/<paramref name="hm"/> (or the current month when both are null).
    /// Returns <c>("future", null)</c> for future months, <c>("unavailable", null)</c> for old un-snapshotted months.
    /// </summary>
    public async Task<(string? Error, RankingMonthInfo? Month)> ResolveAsync(int? hy, int? hm, CancellationToken ct = default)
    {
        var cur = await CurrentAsync(ct);
        var targetHy = hy ?? cur.Year;
        var targetHm = hm ?? cur.Month;
        RunHijri(() => { HijriCalendar.ValidateMonth(targetHy, targetHm); return true; });

        var targetOrd = targetHy * 12 + targetHm;
        var curOrd = cur.Year * 12 + cur.Month;
        if (targetOrd > curOrd)
        {
            return ("future", null);
        }

        var info = await GetMonthAsync(targetHy, targetHm, ct);
        if (info.Status == "final" || targetOrd == curOrd)
        {
            return (null, info);
        }

        if (cur.Year > HijriCalendar.MinYear || cur.Month > 1)
        {
            var (prevHy, prevHm) = RunHijri(() => HijriCalendar.Shift(cur.Year, cur.Month, -1));
            if (targetHy == prevHy && targetHm == prevHm)
            {
                return (null, info);
            }
        }

        return ("unavailable", null);
    }

    private T RunHijri<T>(Func<T> op)
    {
        try
        {
            return op();
        }
        catch (ArgumentOutOfRangeException ex)
        {
            logger.LogError(ex, "Hijri date or month is outside the supported umalqura.json table ({MinYear}-{MaxYear} AH).", HijriCalendar.MinYear, HijriCalendar.MaxYear);
            throw;
        }
    }
}
