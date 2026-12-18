using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Push;

namespace RegalElfajr.Api.Features.Logs;

/// <summary>Why a pushed log was not stored (the <c>reason</c> of a rejected row, lowercase).</summary>
public enum LogCheck { Ok, Habit, Value, Window }

/// <summary>
/// Pure checks for pushed logs. Honesty is the real guarantee (PRD §7); these rules are a backstop that rejects
/// future dates and back-dating while still accepting logs a device made offline days ago.
/// </summary>
public static class SyncRules
{
    public const int MaxLogsPerRequest = 500;
    public static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(10);
    public const int MaxAgeDays = 400;

    /// <summary>The device's zone, or Africa/Cairo when it is missing or unknown.</summary>
    public static TimeZoneInfo ZoneOf(string? id) =>
        TimeZoneInfo.FindSystemTimeZoneById(PushEndpointValidator.NormalizeTimeZone(id));

    /// <summary>
    /// Checks one log. <paramref name="stored"/> is the edit time to keep: clamped to now + 10 min, whole milliseconds, UTC.
    /// The date must be the edit's local day or the day before it, and at most 400 local days old.
    /// </summary>
    public static LogCheck Check(DateOnly date, string habitKey, int value, DateTimeOffset updatedAt, DateTimeOffset now,
        TimeZoneInfo zone, out DateTimeOffset stored)
    {
        var clamped = updatedAt > now + ClockSkew ? now + ClockSkew : updatedAt;
        stored = new DateTimeOffset(clamped.UtcDateTime.Ticks - clamped.UtcDateTime.Ticks % TimeSpan.TicksPerMillisecond, TimeSpan.Zero);

        if (!HabitKeys.IsValid(habitKey)) return LogCheck.Habit;
        if (!HabitKeys.IsValidValue(habitKey, value)) return LogCheck.Value;

        var editDay = LocalDate(stored, zone);
        var today = LocalDate(now, zone);
        if (date > editDay || date < editDay.AddDays(-1)) return LogCheck.Window;
        if (date < today.AddDays(-MaxAgeDays)) return LogCheck.Window;
        return LogCheck.Ok;
    }

    private static DateOnly LocalDate(DateTimeOffset moment, TimeZoneInfo zone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(moment, zone).DateTime);

    public static string Reason(LogCheck check) => check.ToString().ToLowerInvariant();
}
