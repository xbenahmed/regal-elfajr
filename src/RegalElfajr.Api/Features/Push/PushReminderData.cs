using System.Text.Json;
using RegalElfajr.Api.Domain.Prayer;

namespace RegalElfajr.Api.Features.Push;

/// <summary>Reminder options shared with the Angular app, loaded from the embedded <c>push-reminders.json</c>.</summary>
public static class PushReminderData
{
    private sealed record Data(
        IReadOnlyList<int> AllowedMinutes,
        IReadOnlyDictionary<Prayer, string> PrayerLabels,
        IReadOnlyDictionary<int, string> MinuteLabels,
        int FajrLogAfterMinutes);

    private static readonly Lazy<Data> Loaded = new(Load);

    /// <summary>Minutes before the prayer a reminder may use (0 = at the adhan).</summary>
    public static IReadOnlyList<int> AllowedMinutes => Loaded.Value.AllowedMinutes;

    /// <summary>Minutes after Fajr at which the «سجّل فجرك» reminder is sent.</summary>
    public static int FajrLogAfterMinutes => Loaded.Value.FajrLogAfterMinutes;

    /// <summary>Arabic name of a prayer (e.g. «الفجر»).</summary>
    public static string PrayerLabel(Prayer prayer) => Loaded.Value.PrayerLabels[prayer];

    /// <summary>Arabic label of a minute choice with Latin digits (e.g. «نص ساعة», «5 دقايق»).</summary>
    public static string MinuteLabel(int minutes) => Loaded.Value.MinuteLabels[minutes];

    private static Data Load()
    {
        using var stream = typeof(PushReminderData).Assembly.GetManifestResourceStream("RegalElfajr.push-reminders.json")
            ?? throw new InvalidOperationException("Embedded resource RegalElfajr.push-reminders.json is missing.");
        using var doc = JsonDocument.Parse(stream);
        var root = doc.RootElement;

        var allowed = root.GetProperty("allowedMinutes").EnumerateArray().Select(e => e.GetInt32()).ToArray();
        var prayers = new Dictionary<Prayer, string>();
        foreach (var p in root.GetProperty("prayers").EnumerateArray())
            prayers[Enum.Parse<Prayer>(p.GetProperty("key").GetString()!, ignoreCase: true)] = p.GetProperty("label").GetString()!;
        var minutes = root.GetProperty("minuteLabels").EnumerateObject()
            .ToDictionary(p => int.Parse(p.Name), p => p.Value.GetString()!);
        var after = root.GetProperty("fajrLog").GetProperty("afterMinutes").GetInt32();
        return new Data(allowed, prayers, minutes, after);
    }
}
