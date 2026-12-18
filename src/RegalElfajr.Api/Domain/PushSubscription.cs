namespace RegalElfajr.Api.Domain;

/// <summary>
/// One browser's Web Push registration for prayer reminders. Anonymous by design:
/// it stores the governorate id, time zone, digits and reminder choices, and nothing else about the person —
/// no lat/lng, no IP, no user agent, no name, no logs. <see cref="UserId"/> stays null until linked to an account.
/// </summary>
public class PushSubscription
{
    public Guid Id { get; set; }

    /// <summary>Set when a signed-in user's request registers this subscription (M2). Null for guests.</summary>
    public Guid? UserId { get; set; }

    /// <summary>The push service URL (an allow-listed host, validated on write).</summary>
    public string Endpoint { get; set; } = string.Empty;

    /// <summary>SHA-256 of <see cref="Endpoint"/>, computed on the server; the unique lookup key.</summary>
    public byte[] EndpointHash { get; set; } = [];

    public string P256dh { get; set; } = string.Empty;

    public string Auth { get; set; } = string.Empty;

    /// <summary>Id of one of the 27 governorates (never coordinates).</summary>
    public string Governorate { get; set; } = string.Empty;

    /// <summary>IANA time zone id; falls back to Africa/Cairo.</summary>
    public string TimeZone { get; set; } = "Africa/Cairo";

    /// <summary>"ar" or "latn": how digits are written in the notification.</summary>
    public string Digits { get; set; } = "ar";

    /// <summary>Minutes before each prayer (0 = at the adhan); null = reminder off.</summary>
    public short? FajrMinutes { get; set; }
    public short? DhuhrMinutes { get; set; }
    public short? AsrMinutes { get; set; }
    public short? MaghribMinutes { get; set; }
    public short? IshaMinutes { get; set; }

    /// <summary>Opt-in «سجّل فجرك» reminder 20 minutes after Fajr, sent only when Fajr is not logged.</summary>
    public bool FajrLogReminder { get; set; }

    /// <summary>The subscriber's local date for which the app said "Fajr logged". Nothing else about logs is stored.</summary>
    public DateOnly? FajrLoggedOn { get; set; }

    /// <summary>Scheduler watermark: every reminder due up to this instant has been handled. Equals CreatedAt on insert.</summary>
    public DateTimeOffset LastReminderAt { get; set; }

    /// <summary>Consecutive failed sends; the row is deleted after 5.</summary>
    public int FailureCount { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Idempotency record ensuring each (subscription, prayer, CairoDate) reminder is sent at most once.</summary>
public class PushSendLog
{
    public Guid SubscriptionId { get; set; }

    /// <summary>Prayer key: fajr, dhuhr, asr, maghrib, isha, or fajr_log.</summary>
    public string PrayerKey { get; set; } = string.Empty;

    public DateOnly CairoDate { get; set; }

    public DateTimeOffset SentAt { get; set; }
}
