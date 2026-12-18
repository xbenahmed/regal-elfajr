using RegalElfajr.Api.Features.Logs;

namespace RegalElfajr.Tests.Logs;

public class SyncRulesTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeZoneInfo Cairo = SyncRules.ZoneOf("Africa/Cairo");

    private static LogCheck Check(string date, DateTimeOffset updatedAt, string habit = "fajr", int value = 2, TimeZoneInfo? zone = null) =>
        SyncRules.Check(DateOnly.Parse(date), habit, value, updatedAt, Now, zone ?? Cairo, out _);

    [Theory]
    [InlineData("fajr", 0, true)] [InlineData("fajr", 2, true)] [InlineData("fajr", 3, false)] [InlineData("isha", -1, false)]
    [InlineData("quran", 604, true)] [InlineData("quran", 605, false)] [InlineData("quran", -1, false)]
    [InlineData("azkar_am", 1, true)] [InlineData("azkar_am", 2, false)] [InlineData("fast_ramadan", 1, true)]
    public void Values_follow_the_habit(string habit, int value, bool ok) =>
        Assert.Equal(ok ? LogCheck.Ok : LogCheck.Value, Check("2026-12-16", Now, habit, value));

    [Theory]
    [InlineData("teleport")] [InlineData("")] [InlineData("FAJR")]
    public void Unknown_habits_are_rejected(string habit) => Assert.Equal(LogCheck.Habit, Check("2026-12-16", Now, habit, 1));

    [Theory]
    [InlineData("2026-12-16", LogCheck.Ok)]
    [InlineData("2026-12-15", LogCheck.Ok)]
    [InlineData("2026-12-14", LogCheck.Window)]
    [InlineData("2026-12-17", LogCheck.Window)]
    public void A_log_may_be_for_the_edit_day_or_the_day_before(string date, LogCheck expected) =>
        Assert.Equal(expected, Check(date, Now));

    [Fact]
    public void The_edit_time_is_clamped_to_ten_minutes_ahead()
    {
        // A device claiming it edited in 2 days cannot unlock a date 2 days ahead.
        Assert.Equal(LogCheck.Window, Check("2026-12-18", Now.AddDays(2)));
        SyncRules.Check(new DateOnly(2026, 12, 16), "fajr", 2, Now.AddDays(2), Now, Cairo, out var stored);
        Assert.Equal(Now.AddMinutes(10), stored);
    }

    [Fact]
    public void An_offline_log_made_days_ago_is_accepted_for_its_own_day()
    {
        var edited = new DateTimeOffset(2026, 12, 10, 3, 20, 11, 123, TimeSpan.Zero);
        Assert.Equal(LogCheck.Ok, Check("2026-12-10", edited));
        Assert.Equal(LogCheck.Ok, Check("2026-12-09", edited));
        Assert.Equal(LogCheck.Window, Check("2026-12-08", edited));
    }

    [Fact]
    public void The_device_zone_decides_the_day_near_midnight()
    {
        // 22:30 UTC on the 15th is 00:30 on the 16th in Cairo (UTC+2 in December), still the 15th in London.
        var edited = new DateTimeOffset(2026, 12, 15, 22, 30, 0, TimeSpan.Zero);
        var london = SyncRules.ZoneOf("Europe/London");
        Assert.Equal(LogCheck.Ok, SyncRules.Check(new DateOnly(2026, 12, 16), "fajr", 2, edited, Now, Cairo, out _));
        Assert.Equal(LogCheck.Window, SyncRules.Check(new DateOnly(2026, 12, 16), "fajr", 2, edited, Now, london, out _));
    }

    [Fact]
    public void Cairo_summer_time_is_respected()
    {
        // Cairo is UTC+3 in July: 21:30 UTC on the 15th is already the 16th there.
        var now = new DateTimeOffset(2026, 7, 16, 10, 0, 0, TimeSpan.Zero);
        var edited = new DateTimeOffset(2026, 7, 15, 21, 30, 0, TimeSpan.Zero);
        Assert.Equal(LogCheck.Ok, SyncRules.Check(new DateOnly(2026, 7, 16), "fajr", 2, edited, now, Cairo, out _));
    }

    [Fact]
    public void Logs_older_than_400_days_are_rejected_even_when_the_edit_time_matches()
    {
        var edited = new DateTimeOffset(2025, 10, 1, 8, 0, 0, TimeSpan.Zero); // 441 days before Now
        Assert.Equal(LogCheck.Window, Check("2025-10-01", edited));
        var recent = Now.AddDays(-399);
        Assert.Equal(LogCheck.Ok, Check(DateOnly.FromDateTime(recent.UtcDateTime).ToString("yyyy-MM-dd"), recent));
    }

    [Theory]
    [InlineData(null)] [InlineData("")] [InlineData("Mars/Olympus")] [InlineData("../../etc")]
    public void An_invalid_zone_falls_back_to_Cairo(string? id) => Assert.Equal(Cairo.Id, SyncRules.ZoneOf(id).Id);

    [Fact]
    public void Stored_times_are_whole_milliseconds()
    {
        var edited = new DateTimeOffset(2026, 12, 16, 9, 0, 0, TimeSpan.Zero).AddTicks(12345);
        SyncRules.Check(new DateOnly(2026, 12, 16), "fajr", 2, edited, Now, Cairo, out var stored);
        Assert.Equal(0, stored.Ticks % TimeSpan.TicksPerMillisecond);
    }
}
