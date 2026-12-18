namespace RegalElfajr.Api.Domain;

/// <summary>One habit on one day for one user (PRD §8). Unique per (UserId, Date, HabitKey): last write wins.</summary>
public class DailyLog
{
    public long Id { get; set; }

    public Guid UserId { get; set; }

    public DateOnly Date { get; set; }

    /// <summary>One of <see cref="HabitKeys.All"/>.</summary>
    public string HabitKey { get; set; } = string.Empty;

    /// <summary>Prayers: 0 missed · 1 home · 2 mosque. Checkboxes: 0 | 1. Quran: pages.</summary>
    public int Value { get; set; }

    /// <summary>When the user made the change on the device (the last-write-wins clock). Whole milliseconds, UTC.</summary>
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Per-user change counter value at the last write; the sync cursor pulls rows with Version greater than it.</summary>
    public long Version { get; set; }
}
