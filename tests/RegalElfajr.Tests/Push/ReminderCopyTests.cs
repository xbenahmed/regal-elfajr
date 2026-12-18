using System.Text.Json;
using RegalElfajr.Api.Domain.Prayer;
using RegalElfajr.Api.Features.Push;
using PrayerKind = RegalElfajr.Api.Domain.Prayer.Prayer;

namespace RegalElfajr.Tests.Push;

public class ReminderCopyTests
{
    private static readonly TimeZoneInfo Cairo = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");
    private static readonly Governorate CairoGov = Governorates.Find("cairo")!;
    private static PrayerDay Day(string gov, DateOnly d) { var g = Governorates.Find(gov)!; return PrayerCalculator.Compute(d, g.Lat, g.Lng); }

    private static DueReminder Reminder(PrayerKind prayer, int minutes, DateOnly date, string gov = "cairo", ReminderKind kind = ReminderKind.BeforePrayer)
    {
        var at = Day(gov, date).At(prayer);
        return new DueReminder(kind, prayer, date, at, at.AddMinutes(-minutes), minutes, TimeSpan.FromMinutes(5), "t");
    }

    [Fact]
    public void Fajr_thirty_minutes_arabic_digits()
    {
        var c = ReminderCopy.For(Reminder(PrayerKind.Fajr, 30, new DateOnly(2026, 12, 15)), CairoGov, Cairo, "ar");
        Assert.Equal("فاضل نص ساعة على الفجر", c.Title);
        Assert.Equal("الفجر الساعة ٥:١١ ص حسب مواقيت القاهرة. يلا قوم اتوضّى وانزل المسجد.", c.Body);
    }

    [Fact]
    public void Latin_digits_keep_the_clock_in_latin()
    {
        var c = ReminderCopy.For(Reminder(PrayerKind.Fajr, 30, new DateOnly(2026, 12, 15)), CairoGov, Cairo, "latn");
        Assert.Contains("5:11 ص", c.Body);
    }

    [Fact]
    public void Asr_uses_the_other_prayers_template()
    {
        var c = ReminderCopy.For(Reminder(PrayerKind.Asr, 15, new DateOnly(2026, 12, 15)), CairoGov, Cairo, "ar");
        Assert.Equal("فاضل ربع ساعة على العصر", c.Title);
        Assert.Equal("العصر الساعة ٢:٣٨ م حسب مواقيت القاهرة. لو تقدر صلّيها في المسجد.", c.Body);
    }

    [Fact]
    public void Digits_in_minute_labels_follow_the_setting()
    {
        var ar = ReminderCopy.For(Reminder(PrayerKind.Fajr, 5, new DateOnly(2026, 12, 15)), CairoGov, Cairo, "ar");
        var latn = ReminderCopy.For(Reminder(PrayerKind.Fajr, 5, new DateOnly(2026, 12, 15)), CairoGov, Cairo, "latn");
        Assert.Equal("فاضل ٥ دقايق على الفجر", ar.Title);
        Assert.Equal("فاضل 5 دقايق على الفجر", latn.Title);
    }

    [Fact]
    public void At_adhan_time_title()
    {
        var c = ReminderCopy.For(Reminder(PrayerKind.Dhuhr, 0, new DateOnly(2026, 12, 15)), CairoGov, Cairo, "ar");
        Assert.Equal("دخل وقت الظهر", c.Title);
    }

    [Fact]
    public void Fajr_log_copy()
    {
        var c = ReminderCopy.For(Reminder(PrayerKind.Fajr, 20, new DateOnly(2026, 12, 15), kind: ReminderKind.FajrLog), CairoGov, Cairo, "ar");
        Assert.Equal("سجّلت صلاة الفجر؟", c.Title);
        Assert.Equal("لو صلّيت الفجر في المسجد، سجّلها دلوقتي في «رجال الفجر».", c.Body);
    }

    [Fact]
    public void Test_copy()
    {
        var c = ReminderCopy.Test();
        Assert.Equal("الإشعارات شغالة", c.Title);
        Assert.Equal("كده هيوصلك تذكير قبل الصلاة بالوقت اللي اخترته.", c.Body);
    }

    [Fact]
    public void Every_allowed_minute_has_a_title_for_every_prayer()
    {
        foreach (var m in PushReminderData.AllowedMinutes)
            foreach (var p in Enum.GetValues<PrayerKind>())
            {
                var c = ReminderCopy.For(Reminder(p, m, new DateOnly(2026, 12, 15)), CairoGov, Cairo, "ar");
                Assert.False(string.IsNullOrWhiteSpace(c.Title));
                Assert.Contains(PushReminderData.PrayerLabel(p), c.Title);
            }
    }

    [Fact]
    public void Clock_on_the_dst_days_matches_the_adhan_js_fixture()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "prayer-times.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var checkedRows = 0;
        foreach (var row in doc.RootElement.GetProperty("rows").EnumerateArray())
        {
            var date = row.GetProperty("date").GetString()!;
            if (row.GetProperty("governorate").GetString() != "cairo" || date is not ("2026-04-23" or "2026-04-24" or "2026-04-25" or "2026-10-29" or "2026-10-30" or "2026-10-31"))
                continue;
            foreach (var key in new[] { "fajr", "dhuhr", "asr", "maghrib", "isha" })
            {
                var utc = DateTimeOffset.Parse(row.GetProperty("utc").GetProperty(key).GetString()!, null, System.Globalization.DateTimeStyles.AssumeUniversal);
                Assert.Equal(row.GetProperty("cairoClock").GetProperty(key).GetString(), ReminderCopy.Clock(utc, Cairo, "latn"));
                checkedRows++;
            }
        }
        Assert.Equal(30, checkedRows);
    }
}
