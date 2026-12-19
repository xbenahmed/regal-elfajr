using System.Globalization;
using RegalElfajr.Api.Domain.Prayer;

namespace RegalElfajr.Api.Features.Push;

/// <summary>Notification wording. No verse, hadith or dua.</summary>
public static class ReminderCopy
{
    /// <summary>A notification's title and body.</summary>
    public sealed record Text(string Title, string Body);

    /// <summary>The text for one due reminder, using the subscriber's governorate, time zone and digits.</summary>
    public static Text For(DueReminder reminder, Governorate governorate, TimeZoneInfo timeZone, string digits)
    {
        var prayer = PushReminderData.PrayerLabel(reminder.Prayer);

        if (reminder.Kind == ReminderKind.ScheduledTest)
            return ScheduledTest();

        if (reminder.Kind == ReminderKind.Azkar)
            return reminder.Key == "azkar_pm"
                ? new Text("وقت أذكار المساء", "لو لسه ماقرأتش أذكار المساء، افتحها دلوقتي في «رجال الفجر».")
                : new Text("وقت أذكار الصباح", "لو لسه ماقرأتش أذكار الصباح، افتحها دلوقتي في «رجال الفجر».");

        if (reminder.Kind == ReminderKind.FajrLog)
            return new Text("سجّلت صلاة الفجر؟", "لو صلّيت الفجر في المسجد، سجّلها دلوقتي في «رجال الفجر».");

        var title = reminder.Minutes == 0
            ? $"دخل وقت {prayer}"
            : $"فاضل {Digits(PushReminderData.MinuteLabel(reminder.Minutes), digits)} على {prayer}";

        var clock = Clock(reminder.PrayerAt, timeZone, digits);
        var ending = reminder.Prayer == Prayer.Fajr
            ? "يلا قوم اتوضّى وانزل المسجد."
            : "لو تقدر صلّيها في المسجد.";
        return new Text(title, $"{prayer} الساعة {clock} حسب مواقيت {governorate.Name}. {ending}");
    }

    /// <summary>The copy of the «جرّب الإشعار» test notification.</summary>
    public static Text Test() => new("الإشعارات شغالة", "كده هيوصلك تذكير قبل الصلاة بالوقت اللي اخترته.");

    /// <summary>The copy of the 2-minute scheduled pipeline test.</summary>
    public static Text ScheduledTest() => new("تجربة الإشعار المجدول شغالة", "ده وصل من نفس المسار المجدول اللي بيبعتلك مواعيد الصلاة والأذكار.");

    /// <summary>12-hour clock with ص/م in the subscriber's zone, e.g. «٥:١١ ص».</summary>
    public static string Clock(DateTimeOffset instant, TimeZoneInfo timeZone, string digits)
    {
        var local = TimeZoneInfo.ConvertTime(instant, timeZone);
        var hour = local.Hour % 12 == 0 ? 12 : local.Hour % 12;
        var text = $"{hour}:{local.Minute.ToString("00", CultureInfo.InvariantCulture)} {(local.Hour < 12 ? "ص" : "م")}";
        return Digits(text, digits);
    }

    /// <summary>Converts Latin digits to Arabic-Indic digits when the subscriber chose "ar".</summary>
    public static string Digits(string value, string digits) =>
        digits == "ar"
            ? string.Create(value.Length, value, static (span, v) =>
            {
                for (var i = 0; i < v.Length; i++)
                    span[i] = v[i] is >= '0' and <= '9' ? (char)('٠' + (v[i] - '0')) : v[i];
            })
            : value;
}
