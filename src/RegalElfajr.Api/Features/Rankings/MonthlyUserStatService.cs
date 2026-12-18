using Microsoft.EntityFrameworkCore;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;

namespace RegalElfajr.Api.Features.Rankings;

/// <summary>
/// Maintains compact <see cref="MonthlyUserStat"/> aggregates using the exact same <see cref="PointsEngine"/>
/// rules as <see cref="MonthLedger"/> (white days, Ramadan, Hijri offset, cross-month mosque streaks).
/// Always computes from raw <see cref="DailyLog"/> rows for affected users, so edits and late offline LWW syncs never drift.
/// </summary>
public sealed class MonthlyUserStatService(
    AppDbContext db,
    RankingCalendar calendar,
    AppSettingsService settings,
    TimeProvider time)
{
    public async Task RecomputeForUserDatesAsync(Guid userId, IReadOnlyCollection<DateOnly> dates, CancellationToken ct = default)
    {
        if (dates.Count == 0) return;
        var hijriOffset = await settings.GetHijriOffsetAsync(ct);

        var months = dates
            .Select(d =>
            {
                var h = HijriCalendar.ToHijri(d, hijriOffset);
                return (h.Year, h.Month);
            })
            .Distinct()
            .ToList();

        foreach (var (hy, hm) in months)
        {
            await RecomputeForUsersAsync(hy, hm, [userId], ct);
        }
    }

    public async Task RecomputeForUsersAsync(int hy, int hm, IReadOnlyCollection<Guid> userIds, CancellationToken ct = default)
    {
        if (userIds.Count == 0) return;
        var info = await calendar.GetMonthAsync(hy, hm, ct);
        var today = EgyptTime.Today(time);
        var effectiveEnd = info.To < today ? info.To : today;
        if (effectiveEnd < info.From) return;

        var ids = userIds.Distinct().ToList();
        var lookbackStart = info.From.AddDays(-MonthLedger.MaxLookbackDays);

        var logs = await db.DailyLogs.AsNoTracking()
            .Where(l => ids.Contains(l.UserId) && l.Date >= lookbackStart && l.Date <= effectiveEnd)
            .Select(l => new { l.UserId, l.Date, l.HabitKey, l.Value })
            .ToListAsync(ct);

        var goals = await db.UserHabits.AsNoTracking()
            .Where(h => ids.Contains(h.UserId) && h.HabitKey == HabitKeys.Quran && h.DailyTarget != null)
            .Select(h => new { h.UserId, Target = h.DailyTarget!.Value })
            .ToDictionaryAsync(x => x.UserId, x => x.Target, ct);

        var existing = await db.MonthlyUserStats
            .Where(s => s.HijriYear == hy && s.HijriMonth == hm && ids.Contains(s.UserId))
            .ToDictionaryAsync(s => s.UserId, ct);

        var byUser = logs.GroupBy(l => l.UserId).ToDictionary(g => g.Key, g => g.ToList());
        var now = time.GetUtcNow();

        foreach (var uid in ids)
        {
            if (!byUser.TryGetValue(uid, out var userLogs))
            {
                if (existing.TryGetValue(uid, out var stale)) db.MonthlyUserStats.Remove(stale);
                continue;
            }

            var goal = goals.TryGetValue(uid, out var g) ? g : 5;
            var days = new Dictionary<DateOnly, DayLogSummary>();
            var mosqueBefore = new HashSet<DateOnly>();

            foreach (var r in userLogs)
            {
                if (r.Date < info.From)
                {
                    if (r.HabitKey == HabitKeys.Fajr && r.Value == 2) mosqueBefore.Add(r.Date);
                    continue;
                }

                var pts = PointsEngine.PointsFor(r.HabitKey, r.Value, goal, r.Date, info.Offset);
                var isMosque = r.HabitKey == HabitKeys.Fajr && r.Value == 2;
                days.TryGetValue(r.Date, out var cur);
                days[r.Date] = new DayLogSummary(cur.BasePoints + pts, cur.FajrMosque || isMosque);
            }

            var runBefore = 0;
            if (days.TryGetValue(info.From, out var firstDay) && firstDay.FajrMosque)
            {
                for (var d = info.From.AddDays(-1); d >= lookbackStart; d = d.AddDays(-1))
                {
                    if (mosqueBefore.Contains(d)) runBefore++;
                    else break;
                }
            }

            var stats = PointsEngine.Compute(days, info.From, info.To, runBefore);
            if (stats.FajrMosqueDays == 0 && stats.Points == 0)
            {
                if (existing.TryGetValue(uid, out var stale)) db.MonthlyUserStats.Remove(stale);
                continue;
            }

            if (existing.TryGetValue(uid, out var row))
            {
                row.FajrMosqueDays = stats.FajrMosqueDays;
                row.Points = stats.Points;
                row.LongestStreak = stats.LongestStreak;
                row.UpdatedAt = now;
            }
            else
            {
                db.MonthlyUserStats.Add(new MonthlyUserStat
                {
                    HijriYear = hy,
                    HijriMonth = hm,
                    UserId = uid,
                    FajrMosqueDays = stats.FajrMosqueDays,
                    Points = stats.Points,
                    LongestStreak = stats.LongestStreak,
                    UpdatedAt = now,
                });
            }
        }

        await db.SaveChangesAsync(ct);
    }

    /// <summary>Full rebuild of one Hijri month from raw DailyLog rows (used nightly and before finalization).</summary>
    public async Task<int> RebuildMonthAsync(int hy, int hm, CancellationToken ct = default)
    {
        var info = await calendar.GetMonthAsync(hy, hm, ct);
        var today = EgyptTime.Today(time);
        var effectiveEnd = info.To < today ? info.To : today;
        if (effectiveEnd < info.From) return 0;

        var ledger = await MonthLedger.BuildAsync(db, info.From, info.To, info.Offset, today, ct);
        var now = time.GetUtcNow();

        await db.MonthlyUserStats
            .Where(s => s.HijriYear == hy && s.HijriMonth == hm)
            .ExecuteDeleteAsync(ct);

        var rows = ledger.GlobalRanked.Select(r => new MonthlyUserStat
        {
            HijriYear = hy,
            HijriMonth = hm,
            UserId = r.UserId,
            FajrMosqueDays = r.FajrMosqueDays,
            Points = r.Points,
            LongestStreak = r.LongestStreak,
            UpdatedAt = now,
        }).ToList();

        if (rows.Count > 0)
        {
            db.MonthlyUserStats.AddRange(rows);
            await db.SaveChangesAsync(ct);
        }

        return rows.Count;
    }
}
