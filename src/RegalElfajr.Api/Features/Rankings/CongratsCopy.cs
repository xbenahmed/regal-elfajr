using System.Text;
using RegalElfajr.Api.Domain;

namespace RegalElfajr.Api.Features.Rankings;

/// <summary>Appendix A plain-Arabic templates for private congratulation messages with Arabic-Indic digits.</summary>
public static class CongratsCopy
{
    private static readonly char[] ArabicIndic = ['٠', '١', '٢', '٣', '٤', '٥', '٦', '٧', '٨', '٩'];

    public static string ToArabicDigits(int value)
    {
        var raw = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var sb = new StringBuilder(raw.Length);
        foreach (var ch in raw)
        {
            sb.Append(ch is >= '0' and <= '9' ? ArabicIndic[ch - '0'] : ch);
        }
        return sb.ToString();
    }

    public static string Title(string displayName) => $"مبروك يا {displayName}";

    public static string GlobalBody(int hy, int hm, int rank, int fajrMosqueDays) =>
        $"إنت من أفضل ١٠٠ في «رجال الفجر» في شهر {HijriCalendar.MonthNames[hm - 1]} {ToArabicDigits(hy)}: " +
        $"المركز {ToArabicDigits(rank)} بـ{ToArabicDigits(fajrMosqueDays)} يوم فجر في المسجد. " +
        "تقدر تنزّل شهادة التقدير من «لوحة الشرف». كمّل على كده!";

    public static string GroupBody(string groupName, int hy, int hm, int rank, int fajrMosqueDays) =>
        $"إنت من أوائل «{groupName}» في شهر {HijriCalendar.MonthNames[hm - 1]} {ToArabicDigits(hy)}: " +
        $"المركز {ToArabicDigits(rank)} بـ{ToArabicDigits(fajrMosqueDays)} يوم فجر في المسجد. " +
        "تقدر تنزّل شهادة التقدير من «لوحة الشرف». كمّل على كده!";
}
