using RegalElfajr.Api.Domain.Prayer;

namespace RegalElfajr.Api.Features.Push;

/// <summary>Which kind of reminder is due.</summary>
public enum ReminderKind { BeforePrayer, FajrLog }

/// <summary>A subscriber's reminder choices (only the enabled prayers are in <see cref="Minutes"/>).</summary>
public sealed record ReminderPrefs(
    IReadOnlyDictionary<Prayer, int> Minutes,
    string Governorate,
    TimeZoneInfo TimeZone,
    bool FajrLogReminder = false,
    DateOnly? FajrLoggedOn = null);

/// <summary>One notification to send now.</summary>
public sealed record DueReminder(
    ReminderKind Kind,
    Prayer Prayer,
    DateOnly LocalDate,
    DateTimeOffset PrayerAt,
    DateTimeOffset DueAt,
    int Minutes,
    TimeSpan Ttl,
    string Tag);

/// <summary>What to send, how many were skipped, and the new watermark.</summary>
public sealed record ScheduleResult(IReadOnlyList<DueReminder> Send, int Skipped, DateTimeOffset Watermark);

/// <summary>Pure scheduling rules for pre-prayer and post-Fajr reminders.</summary>
public static class ReminderScheduler
{
    private static readonly TimeSpan AdhanTtl = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan FajrLogTtl = TimeSpan.FromHours(1);
    private static readonly TimeSpan MinimumLead = TimeSpan.FromSeconds(60);

    public static ScheduleResult Due(ReminderPrefs prefs, DateTimeOffset watermark, DateTimeOffset now,
        Func<string, DateOnly, PrayerDay> timesFor, TimeSpan grace)
    {
        var candidates = new List<(ReminderKind Kind, Prayer Prayer, DateOnly Date, DateTimeOffset PrayerAt, DateTimeOffset Due, int Minutes)>();
        var localToday = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, prefs.TimeZone).DateTime);

        for (var offset = -1; offset <= 1; offset++)
        {
            var date = localToday.AddDays(offset);
            PrayerDay? day = null;
            foreach (var (prayer, minutes) in prefs.Minutes)
            {
                day ??= timesFor(prefs.Governorate, date);
                var prayerAt = day.At(prayer);
                candidates.Add((ReminderKind.BeforePrayer, prayer, date, prayerAt, prayerAt.AddMinutes(-minutes), minutes));
            }

            if (prefs.FajrLogReminder)
            {
                day ??= timesFor(prefs.Governorate, date);
                var after = PushReminderData.FajrLogAfterMinutes;
                candidates.Add((ReminderKind.FajrLog, Prayer.Fajr, date, day.Fajr, day.Fajr.AddMinutes(after), after));
            }
        }

        var send = new List<DueReminder>();
        var skipped = 0;
        var newWatermark = watermark;

        foreach (var c in candidates.Where(c => c.Due > watermark && c.Due <= now).OrderBy(c => c.Due))
        {
            if (c.Due > newWatermark) newWatermark = c.Due;

            var tooLate = now - c.Due > grace;
            var prayerStarted = c.Kind == ReminderKind.BeforePrayer && c.Minutes > 0 && c.PrayerAt - now < MinimumLead;
            var alreadyLogged = c.Kind == ReminderKind.FajrLog && prefs.FajrLoggedOn == c.Date;
            if (tooLate || prayerStarted || alreadyLogged)
            {
                skipped++;
                continue;
            }

            var stamp = c.Date.ToString("yyyyMMdd");
            send.Add(c.Kind == ReminderKind.FajrLog
                ? new DueReminder(c.Kind, c.Prayer, c.Date, c.PrayerAt, c.Due, c.Minutes, FajrLogTtl, $"fajrlog-{stamp}")
                : new DueReminder(c.Kind, c.Prayer, c.Date, c.PrayerAt, c.Due, c.Minutes,
                    c.Minutes == 0 ? AdhanTtl : c.PrayerAt - now, $"{c.Prayer.ToString().ToLowerInvariant()}-{stamp}"));
        }

        return new ScheduleResult(send, skipped, newWatermark);
    }
}
