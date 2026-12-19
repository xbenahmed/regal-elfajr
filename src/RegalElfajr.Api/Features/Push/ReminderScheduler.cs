using RegalElfajr.Api.Domain.Prayer;

namespace RegalElfajr.Api.Features.Push;

/// <summary>Which kind of reminder is due.</summary>
public enum ReminderKind { BeforePrayer, FajrLog, Azkar, ScheduledTest }

/// <summary>A subscriber's reminder choices (only the enabled prayers are in <see cref="Minutes"/>).</summary>
public sealed record ReminderPrefs(
    IReadOnlyDictionary<Prayer, int> Minutes,
    string Governorate,
    TimeZoneInfo TimeZone,
    bool FajrLogReminder = false,
    DateOnly? FajrLoggedOn = null,
    int? AzkarAmMinutes = null,
    int? AzkarPmMinutes = null,
    DateOnly? AzkarAmLoggedOn = null,
    DateOnly? AzkarPmLoggedOn = null,
    DateTimeOffset? ScheduledTestAt = null);

/// <summary>One notification to send now.</summary>
public sealed record DueReminder(
    ReminderKind Kind,
    Prayer Prayer,
    DateOnly LocalDate,
    DateTimeOffset PrayerAt,
    DateTimeOffset DueAt,
    int Minutes,
    TimeSpan Ttl,
    string Tag,
    string Key = "",
    string Url = "/today");

/// <summary>What to send, how many were skipped, the new watermark, and the last skip reason.</summary>
public sealed record ScheduleResult(IReadOnlyList<DueReminder> Send, int Skipped, DateTimeOffset Watermark, string? LastSkipReason = null);

/// <summary>Pure scheduling rules for pre-prayer, post-Fajr, azkar, and scheduled-test reminders.</summary>
public static class ReminderScheduler
{
    private static readonly TimeSpan AdhanTtl = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan FajrLogTtl = TimeSpan.FromHours(1);
    private static readonly TimeSpan AzkarTtl = TimeSpan.FromHours(1);
    private static readonly TimeSpan TestTtl = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan MinimumLead = TimeSpan.FromSeconds(60);

    /// <summary>Deterministic offset in [0, spreadWindow) derived from the subscription id.</summary>
    public static TimeSpan SpreadOffset(Guid subscriptionId, TimeSpan spreadWindow)
    {
        if (spreadWindow <= TimeSpan.Zero || subscriptionId == Guid.Empty) return TimeSpan.Zero;
        Span<byte> bytes = stackalloc byte[16];
        subscriptionId.TryWriteBytes(bytes);
        var bucket = BitConverter.ToUInt32(bytes[..4]);
        var ms = (double)bucket / uint.MaxValue * spreadWindow.TotalMilliseconds;
        return TimeSpan.FromMilliseconds(Math.Min(ms, spreadWindow.TotalMilliseconds));
    }

    public static ScheduleResult Due(ReminderPrefs prefs, DateTimeOffset watermark, DateTimeOffset now,
        Func<string, DateOnly, PrayerDay> timesFor, TimeSpan grace, TimeSpan spread = default, Guid subscriptionId = default)
    {
        var candidates = new List<(ReminderKind Kind, Prayer Prayer, DateOnly Date, DateTimeOffset PrayerAt, DateTimeOffset Due, int Minutes, string Key, string Url)>();
        var localToday = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, prefs.TimeZone).DateTime);
        var jitter = SpreadOffset(subscriptionId, spread);

        for (var offset = -1; offset <= 1; offset++)
        {
            var date = localToday.AddDays(offset);
            PrayerDay? day = null;
            foreach (var (prayer, minutes) in prefs.Minutes)
            {
                day ??= timesFor(prefs.Governorate, date);
                var prayerAt = day.At(prayer);
                // Pre-prayer reminders spread BEFORE their scheduled time (window ENDS at scheduled time, never late).
                var due = prayerAt.AddMinutes(-minutes) - jitter;
                var key = prayer.ToString().ToLowerInvariant();
                candidates.Add((ReminderKind.BeforePrayer, prayer, date, prayerAt, due, minutes, key, "/today"));
            }

            if (prefs.FajrLogReminder)
            {
                day ??= timesFor(prefs.Governorate, date);
                var after = PushReminderData.FajrLogAfterMinutes;
                var due = day.Fajr.AddMinutes(after) + jitter;
                candidates.Add((ReminderKind.FajrLog, Prayer.Fajr, date, day.Fajr, due, after, "fajr_log", "/today"));
            }

            if (prefs.AzkarAmMinutes is { } amMin)
            {
                day ??= timesFor(prefs.Governorate, date);
                var due = day.Fajr.AddMinutes(amMin) + jitter;
                candidates.Add((ReminderKind.Azkar, Prayer.Fajr, date, day.Fajr, due, amMin, "azkar_am", "/azkar/am"));
            }

            if (prefs.AzkarPmMinutes is { } pmMin)
            {
                day ??= timesFor(prefs.Governorate, date);
                var due = day.Asr.AddMinutes(pmMin) + jitter;
                candidates.Add((ReminderKind.Azkar, Prayer.Asr, date, day.Asr, due, pmMin, "azkar_pm", "/azkar/pm"));
            }
        }

        var send = new List<DueReminder>();
        var skipped = 0;
        string? skipReason = null;
        var newWatermark = watermark;

        if (prefs.ScheduledTestAt is { } testAt && testAt <= now)
        {
            var stamp = localToday.ToString("yyyyMMdd");
            send.Add(new DueReminder(
                ReminderKind.ScheduledTest, Prayer.Fajr, localToday, testAt, testAt, 0,
                TestTtl, $"test-{stamp}-{testAt.ToUnixTimeSeconds()}", "test_scheduled", "/account"));
        }

        foreach (var c in candidates.Where(c => c.Due > watermark && c.Due <= now).OrderBy(c => c.Due))
        {
            if (c.Due > newWatermark) newWatermark = c.Due;

            var tooLate = now - c.Due > grace;
            var prayerStarted = c.Kind == ReminderKind.BeforePrayer && c.Minutes > 0 && c.PrayerAt - now < MinimumLead;
            var alreadyLogged =
                (c.Kind == ReminderKind.FajrLog && prefs.FajrLoggedOn == c.Date)
                || (c.Key == "azkar_am" && prefs.AzkarAmLoggedOn == c.Date)
                || (c.Key == "azkar_pm" && prefs.AzkarPmLoggedOn == c.Date);

            if (tooLate || prayerStarted || alreadyLogged)
            {
                skipped++;
                skipReason = tooLate ? "tooLate" : prayerStarted ? "prayerStarted" : "alreadyLogged";
                continue;
            }

            var stamp = c.Date.ToString("yyyyMMdd");
            var ttl = c.Kind switch
            {
                ReminderKind.FajrLog => FajrLogTtl,
                ReminderKind.Azkar => AzkarTtl,
                _ => c.Minutes == 0 ? AdhanTtl : (c.PrayerAt - now > AdhanTtl ? AdhanTtl : c.PrayerAt - now),
            };
            var tag = c.Kind == ReminderKind.FajrLog
                ? $"fajrlog-{stamp}"
                : c.Kind == ReminderKind.Azkar
                    ? $"{c.Key}-{stamp}"
                    : $"{c.Key}-{stamp}";
            send.Add(new DueReminder(c.Kind, c.Prayer, c.Date, c.PrayerAt, c.Due, c.Minutes, ttl, tag, c.Key, c.Url));
        }

        return new ScheduleResult(send, skipped, newWatermark, skipReason);
    }

    /// <summary>Computes the next upcoming reminders strictly after <paramref name="now"/> for diagnostics and admin status.</summary>
    public static IReadOnlyList<NextReminderDto> NextUpcoming(
        ReminderPrefs prefs,
        DateTimeOffset now,
        Func<string, DateOnly, PrayerDay> timesFor,
        int count = 3)
    {
        if (count <= 0) return [];
        var items = new List<NextReminderDto>();
        var localToday = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, prefs.TimeZone).DateTime);

        if (prefs.ScheduledTestAt is { } testAt && testAt > now)
        {
            items.Add(new NextReminderDto("test_scheduled", "تذكير تجريبي مجدول", testAt));
        }

        for (var offset = 0; offset <= 1; offset++)
        {
            var date = localToday.AddDays(offset);
            PrayerDay? day = null;
            foreach (var (prayer, minutes) in prefs.Minutes)
            {
                day ??= timesFor(prefs.Governorate, date);
                var at = day.At(prayer).AddMinutes(-minutes);
                if (at > now)
                {
                    var label = minutes == 0
                        ? PushReminderData.PrayerLabel(prayer)
                        : $"{PushReminderData.PrayerLabel(prayer)} (-{minutes} د)";
                    items.Add(new NextReminderDto(prayer.ToString().ToLowerInvariant(), label, at));
                }
            }
            if (prefs.FajrLogReminder)
            {
                day ??= timesFor(prefs.Governorate, date);
                var at = day.Fajr.AddMinutes(PushReminderData.FajrLogAfterMinutes);
                if (at > now) items.Add(new NextReminderDto("fajr_log", "تسجيل الفجر", at));
            }
            if (prefs.AzkarAmMinutes is { } amMin)
            {
                day ??= timesFor(prefs.Governorate, date);
                var at = day.Fajr.AddMinutes(amMin);
                if (at > now) items.Add(new NextReminderDto("azkar_am", "أذكار الصباح", at));
            }
            if (prefs.AzkarPmMinutes is { } pmMin)
            {
                day ??= timesFor(prefs.Governorate, date);
                var at = day.Asr.AddMinutes(pmMin);
                if (at > now) items.Add(new NextReminderDto("azkar_pm", "أذكار المساء", at));
            }
        }

        return items.OrderBy(i => i.At).Take(count).ToList();
    }
}
