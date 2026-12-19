using RegalElfajr.Api.Domain.Prayer;
using RegalElfajr.Api.Features.Push;
using PrayerKind = RegalElfajr.Api.Domain.Prayer.Prayer;

namespace RegalElfajr.Tests.Push;

public class ReminderSchedulerTests
{
    private static readonly TimeZoneInfo Cairo = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");
    private static readonly TimeSpan Grace = TimeSpan.FromMinutes(10);
    private static readonly Dictionary<(string, DateOnly), PrayerDay> Cache = new();

    private static PrayerDay TimesFor(string governorate, DateOnly date)
    {
        lock (Cache)
        {
            if (!Cache.TryGetValue((governorate, date), out var day))
            {
                var g = Governorates.Find(governorate)!;
                Cache[(governorate, date)] = day = PrayerCalculator.Compute(date, g.Lat, g.Lng);
            }
            return day;
        }
    }

    private static ReminderPrefs Prefs(TimeZoneInfo? tz = null, bool fajrLog = false, DateOnly? loggedOn = null,
        params (PrayerKind, int)[] minutes) =>
        new(minutes.ToDictionary(m => m.Item1, m => m.Item2), "cairo", tz ?? Cairo, fajrLog, loggedOn);

    private static ReminderPrefs FajrOnly(int minutes) => Prefs(null, false, null, (PrayerKind.Fajr, minutes));

    private static DateTimeOffset Fajr(int y, int m, int d) => TimesFor("cairo", new DateOnly(y, m, d)).Fajr;

    private static ScheduleResult Run(ReminderPrefs p, DateTimeOffset watermark, DateTimeOffset now, TimeSpan? grace = null) =>
        ReminderScheduler.Due(p, watermark, now, TimesFor, grace ?? Grace);

    [Fact]
    public void Due_exactly_now_and_ten_seconds_later_is_sent_once()
    {
        var fajr = Fajr(2026, 12, 15);
        var due = fajr.AddMinutes(-30);
        foreach (var now in new[] { due, due.AddSeconds(10) })
        {
            var r = Run(FajrOnly(30), due.AddHours(-1), now);
            var s = Assert.Single(r.Send);
            Assert.Equal(PrayerKind.Fajr, s.Prayer);
            Assert.Equal(due, s.DueAt);
            Assert.Equal(fajr, s.PrayerAt);
            Assert.Equal(fajr - now, s.Ttl);
            Assert.Equal("fajr-20261215", s.Tag);
            Assert.Equal(due, r.Watermark);
        }
    }

    [Fact]
    public void One_second_before_due_nothing_is_sent_and_the_watermark_stays()
    {
        var due = Fajr(2026, 12, 15).AddMinutes(-30);
        var wm = due.AddHours(-1);
        var r = Run(FajrOnly(30), wm, due.AddSeconds(-1));
        Assert.Empty(r.Send);
        Assert.Equal(0, r.Skipped);
        Assert.Equal(wm, r.Watermark);
    }

    [Fact]
    public void The_same_tick_twice_sends_nothing_the_second_time()
    {
        var due = Fajr(2026, 12, 15).AddMinutes(-30);
        var first = Run(FajrOnly(30), due.AddHours(-1), due);
        var second = Run(FajrOnly(30), first.Watermark, due);
        Assert.Single(first.Send);
        Assert.Empty(second.Send);
    }

    [Fact]
    public void After_a_restart_a_reminder_more_than_ten_minutes_late_is_skipped_and_the_watermark_moves()
    {
        var due = Fajr(2026, 12, 15).AddMinutes(-30);
        var r = Run(FajrOnly(30), due.AddHours(-1), due.AddMinutes(11));
        Assert.Empty(r.Send);
        Assert.Equal(1, r.Skipped);
        Assert.Equal(due, r.Watermark);
    }

    [Fact]
    public void A_reminder_is_skipped_when_its_prayer_has_already_started()
    {
        var fajr = Fajr(2026, 12, 15);
        var due = fajr.AddMinutes(-5);
        var r = Run(FajrOnly(5), due.AddHours(-1), fajr.AddSeconds(1), TimeSpan.FromHours(1));
        Assert.Empty(r.Send);
        Assert.Equal(1, r.Skipped);
        Assert.Equal(due, r.Watermark);
    }

    [Fact]
    public void At_adhan_time_reminder_is_sent_at_the_adhan_with_a_thirty_minute_ttl()
    {
        var fajr = Fajr(2026, 12, 15);
        var r = Run(FajrOnly(0), fajr.AddHours(-1), fajr.AddSeconds(1));
        var s = Assert.Single(r.Send);
        Assert.Equal(fajr, s.DueAt);
        Assert.Equal(TimeSpan.FromMinutes(30), s.Ttl);
        Assert.Equal("fajr-20261215", s.Tag);
    }

    [Fact]
    public void At_adhan_time_reminder_more_than_the_grace_late_is_skipped()
    {
        var fajr = Fajr(2026, 12, 15);
        var r = Run(FajrOnly(0), fajr.AddHours(-1), fajr.AddMinutes(11));
        Assert.Empty(r.Send);
        Assert.Equal(1, r.Skipped);
    }

    [Fact]
    public void Prayers_that_are_off_are_never_due()
    {
        var day = TimesFor("cairo", new DateOnly(2026, 12, 15));
        var wm = day.Fajr.AddHours(-3);
        var none = Run(Prefs(), wm, day.Isha.AddHours(1));
        Assert.Empty(none.Send);
        Assert.Equal(wm, none.Watermark);

        var dhuhrOnly = Run(Prefs(null, false, null, (PrayerKind.Dhuhr, 30)), wm, day.Dhuhr.AddMinutes(-30));
        var s = Assert.Single(dhuhrOnly.Send);
        Assert.Equal(PrayerKind.Dhuhr, s.Prayer);
    }

    [Fact]
    public void Two_reminders_due_in_one_window_are_both_sent_in_order()
    {
        var day = TimesFor("cairo", new DateOnly(2026, 12, 15));
        var prefs = Prefs(null, true, null, (PrayerKind.Dhuhr, 0));
        var r = Run(prefs, day.Fajr.AddHours(-1), day.Dhuhr.AddMinutes(9), TimeSpan.FromHours(10));
        Assert.Equal(2, r.Send.Count);
        Assert.Equal(ReminderKind.FajrLog, r.Send[0].Kind);
        Assert.Equal(PrayerKind.Dhuhr, r.Send[1].Prayer);
        Assert.True(r.Send[0].DueAt < r.Send[1].DueAt);
        Assert.Equal(r.Send[1].DueAt, r.Watermark);
    }

    [Fact]
    public void Midnight_picks_the_new_days_fajr_and_does_not_resend_yesterdays_isha()
    {
        var isha = TimesFor("cairo", new DateOnly(2026, 12, 14)).Isha;
        var prefs = Prefs(null, false, null, (PrayerKind.Isha, 30), (PrayerKind.Fajr, 30));
        var midnight = new DateTimeOffset(2026, 12, 15, 0, 0, 0, TimeSpan.FromHours(2));
        var before = Run(prefs, isha, midnight.AddMinutes(-1));
        var after = Run(prefs, before.Watermark, midnight.AddMinutes(1));
        Assert.Empty(before.Send);
        Assert.Empty(after.Send);
        var fajrDue = Fajr(2026, 12, 15).AddMinutes(-30);
        var morning = Run(prefs, after.Watermark, fajrDue);
        var s = Assert.Single(morning.Send);
        Assert.Equal(new DateOnly(2026, 12, 15), s.LocalDate);
        Assert.Equal(PrayerKind.Fajr, s.Prayer);
    }

    [Theory]
    [InlineData(2026, 12, 15)] // normal winter day
    [InlineData(2026, 4, 24)]  // Egypt DST starts: a 23-hour day
    [InlineData(2026, 10, 29)] // Egypt DST ends: a 25-hour day
    [InlineData(2026, 10, 30)]
    public void Full_day_simulation_sends_each_enabled_reminder_exactly_once(int y, int m, int d)
    {
        var date = new DateOnly(y, m, d);
        var prefs = Prefs(null, true, null,
            (PrayerKind.Fajr, 30), (PrayerKind.Dhuhr, 15), (PrayerKind.Asr, 10), (PrayerKind.Maghrib, 5), (PrayerKind.Isha, 0));
        var start = LocalMidnight(date);
        var end = LocalMidnight(date.AddDays(1));
        var wm = start;
        var sent = new List<DueReminder>();
        for (var now = start.AddSeconds(30); now <= end; now = now.AddSeconds(30))
        {
            var r = Run(prefs, wm, now);
            sent.AddRange(r.Send);
            wm = r.Watermark;
        }

        var day = TimesFor("cairo", date);
        var expected = new[]
        {
            day.Fajr.AddMinutes(-30), day.Fajr.AddMinutes(20), day.Dhuhr.AddMinutes(-15), day.Asr.AddMinutes(-10),
            day.Maghrib.AddMinutes(-5), day.Isha,
        }.Order().ToArray();
        Assert.Equal(6, sent.Count);
        Assert.Equal(expected, sent.Select(s => s.DueAt).Order().ToArray());
        Assert.Equal(sent.Count, sent.Select(s => s.Tag).Distinct().Count());
    }

    private static DateTimeOffset LocalMidnight(DateOnly date)
    {
        var local = date.ToDateTime(TimeOnly.MinValue);
        var offset = Cairo.GetUtcOffset(local);
        // At the DST start the local midnight does not exist; GetUtcOffset then reports the standard offset.
        return new DateTimeOffset(local, offset);
    }

    [Fact]
    public void The_local_date_comes_from_the_subscribers_time_zone()
    {
        var london = TimeZoneInfo.FindSystemTimeZoneById("Europe/London");
        var prefs = Prefs(london, false, null, (PrayerKind.Fajr, 0));
        var now = new DateTimeOffset(2026, 12, 15, 23, 30, 0, TimeSpan.Zero); // London 15th 23:30, Cairo 16th 01:30
        var wm = new DateTimeOffset(2026, 12, 14, 0, 0, 0, TimeSpan.Zero);
        var r = Run(prefs, wm, now, TimeSpan.FromDays(3));
        Assert.Equal(new[] { new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 15) }, r.Send.Select(s => s.LocalDate).Order().ToArray());
    }

    [Fact]
    public void A_new_row_with_watermark_now_has_nothing_due_before_it()
    {
        var now = Fajr(2026, 12, 15).AddMinutes(-20); // 30-min reminder was due 10 min ago, but the row is new
        var r = Run(FajrOnly(30), now, now);
        Assert.Empty(r.Send);
        Assert.Equal(0, r.Skipped);
    }

    [Fact]
    public void A_week_old_watermark_skips_everything_old_and_moves_forward()
    {
        var due = Fajr(2026, 12, 15).AddMinutes(-30);
        var now = new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero);
        var r = Run(FajrOnly(30), now.AddDays(-7), now);
        Assert.Empty(r.Send);
        Assert.True(r.Skipped >= 1);
        Assert.Equal(due, r.Watermark);
    }

    [Fact]
    public void Changing_minutes_after_the_first_reminder_sends_a_second_one_with_the_same_tag()
    {
        var fajr = Fajr(2026, 12, 15);
        var first = Run(FajrOnly(30), fajr.AddHours(-1), fajr.AddMinutes(-30));
        var second = Run(FajrOnly(15), first.Watermark, fajr.AddMinutes(-15));
        Assert.Single(second.Send);
        Assert.Equal(first.Send[0].Tag, second.Send[0].Tag);
    }

    [Fact]
    public void Fajr_log_reminder_is_sent_twenty_minutes_after_fajr_when_not_logged()
    {
        var fajr = Fajr(2026, 12, 15);
        var r = Run(Prefs(null, true), fajr.AddHours(-1), fajr.AddMinutes(20));
        var s = Assert.Single(r.Send);
        Assert.Equal(ReminderKind.FajrLog, s.Kind);
        Assert.Equal("fajrlog-20261215", s.Tag);
        Assert.Equal(TimeSpan.FromHours(1), s.Ttl);
    }

    [Fact]
    public void Fajr_log_reminder_is_not_sent_when_fajr_is_logged_today_but_the_watermark_moves()
    {
        var fajr = Fajr(2026, 12, 15);
        var prefs = Prefs(null, true, new DateOnly(2026, 12, 15));
        var r = Run(prefs, fajr.AddHours(-1), fajr.AddMinutes(20));
        Assert.Empty(r.Send);
        Assert.Equal(fajr.AddMinutes(20), r.Watermark);
    }

    [Fact]
    public void Fajr_log_reminder_is_not_sent_for_another_days_log_or_when_the_switch_is_off()
    {
        var fajr = Fajr(2026, 12, 15);
        var yesterdayLogged = Run(Prefs(null, true, new DateOnly(2026, 12, 14)), fajr.AddHours(-1), fajr.AddMinutes(20));
        Assert.Single(yesterdayLogged.Send);
        var off = Run(Prefs(null, false), fajr.AddHours(-1), fajr.AddMinutes(20));
        Assert.Empty(off.Send);
    }
}
