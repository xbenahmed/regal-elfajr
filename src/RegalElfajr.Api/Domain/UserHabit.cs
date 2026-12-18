namespace RegalElfajr.Api.Domain;

/// <summary>A habit the user tracks, with its optional daily target (the Quran page goal lives on <c>quran</c>).</summary>
public class UserHabit
{
    public Guid UserId { get; set; }

    public string HabitKey { get; set; } = string.Empty;

    public bool Enabled { get; set; } = true;

    public int? DailyTarget { get; set; }
}
