namespace RegalElfajr.Api.Domain;

/// <summary>The 11 habit keys of PRD §8, shared with the Angular app (core/habits.ts). Keep both lists identical.</summary>
public static class HabitKeys
{
    public const string Fajr = "fajr";
    public const string Quran = "quran";

    public static readonly IReadOnlyList<string> Prayers = ["fajr", "dhuhr", "asr", "maghrib", "isha"];

    public static readonly IReadOnlyList<string> All =
    [
        "fajr", "dhuhr", "asr", "maghrib", "isha",
        "quran", "azkar_am", "azkar_pm",
        "fast_mon_thu", "fast_white", "fast_ramadan",
    ];

    /// <summary>Largest valid Quran page count in one day (the mushaf has 604 pages).</summary>
    public const int MaxQuranPages = 604;

    public static bool IsValid(string? key) => key is not null && All.Contains(key);

    /// <summary>Prayers: 0 missed · 1 home · 2 mosque. Quran: pages 0–604. Everything else: 0 or 1.</summary>
    public static bool IsValidValue(string key, int value) => key switch
    {
        _ when Prayers.Contains(key) => value is >= 0 and <= 2,
        Quran => value is >= 0 and <= MaxQuranPages,
        _ when All.Contains(key) => value is 0 or 1,
        _ => false,
    };
}
