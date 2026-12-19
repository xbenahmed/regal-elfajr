using System.ComponentModel.DataAnnotations;

namespace RegalElfajr.Api.Features.Push;

/// <summary>
/// Body of <c>PUT /api/push/subscription</c>: the browser's push subscription plus the
/// user's reminder preferences. No location coordinates are ever sent.
/// </summary>
public sealed class PushSubscriptionRequest
{
    /// <summary>Push service URL the browser returned for this subscription.</summary>
    [Required]
    [StringLength(2048)]
    public string Endpoint { get; init; } = string.Empty;

    /// <summary>Encryption keys of the subscription.</summary>
    [Required]
    public PushKeysDto Keys { get; init; } = new();

    /// <summary>Governorate id, used only to pick prayer-time coordinates.</summary>
    [Required]
    [StringLength(64)]
    public string Governorate { get; init; } = string.Empty;

    /// <summary>IANA time zone of the device. Invalid or missing values fall back to Africa/Cairo.</summary>
    [StringLength(64)]
    public string? TimeZone { get; init; }

    /// <summary>Digit style for the notification text: <c>ar</c> (Arabic-Indic) or <c>latn</c>.</summary>
    [Required]
    [StringLength(4)]
    [RegularExpression("^(ar|latn)$")]
    public string Digits { get; init; } = string.Empty;

    /// <summary>Minutes before each prayer to remind at. Null means no reminder for that prayer.</summary>
    [Required]
    public RemindersDto Reminders { get; init; } = new();

    /// <summary>Opt-in «سجّل فجرك» reminder, sent after Fajr only when Fajr is not logged. Off by default.</summary>
    public bool FajrLogReminder { get; init; } = false;

    /// <summary>Optional morning/evening azkar reminders (minutes after Fajr/Asr; null = off).</summary>
    public AzkarRemindersDto? Azkar { get; init; }

    /// <summary>Old browser endpoint replaced during resubscribe/key rotation so stale rows are cleaned up.</summary>
    [StringLength(2048)]
    public string? ReplacesEndpoint { get; init; }

    /// <summary>Auth secret matching <see cref="ReplacesEndpoint"/> (proves ownership when unauthenticated).</summary>
    [StringLength(64)]
    public string? ReplacesAuth { get; init; }
}

/// <summary>Azkar reminder offsets in minutes after Fajr (AM) and Asr (PM). Null means off.</summary>
public sealed class AzkarRemindersDto
{
    [Range(15, 60)]
    public int? Am { get; init; }

    [Range(15, 60)]
    public int? Pm { get; init; }
}

/// <summary>The <c>p256dh</c> and <c>auth</c> keys of a browser push subscription.</summary>
public sealed class PushKeysDto
{
    /// <summary>Client public key (base64url, uncompressed P-256 point).</summary>
    [Required]
    [StringLength(128)]
    public string P256dh { get; init; } = string.Empty;

    /// <summary>Client authentication secret (base64url, 16 bytes).</summary>
    [Required]
    [StringLength(64)]
    public string Auth { get; init; } = string.Empty;
}

/// <summary>Minutes before each prayer to send a reminder. Null means that prayer is off.</summary>
public sealed class RemindersDto
{
    /// <summary>Minutes before Fajr, or null.</summary>
    [Range(0, 60)]
    public int? Fajr { get; init; }

    /// <summary>Minutes before Dhuhr, or null.</summary>
    [Range(0, 60)]
    public int? Dhuhr { get; init; }

    /// <summary>Minutes before Asr, or null.</summary>
    [Range(0, 60)]
    public int? Asr { get; init; }

    /// <summary>Minutes before Maghrib, or null.</summary>
    [Range(0, 60)]
    public int? Maghrib { get; init; }

    /// <summary>Minutes before Isha, or null.</summary>
    [Range(0, 60)]
    public int? Isha { get; init; }
}

/// <summary>
/// Body of <c>DELETE /api/push/subscription</c> and <c>POST /api/push/test</c>.
/// Both must match the stored <c>auth</c> secret.
/// </summary>
public sealed class PushEndpointRequest
{
    /// <summary>Push service URL of the subscription to act on.</summary>
    [Required]
    [StringLength(2048)]
    public string Endpoint { get; init; } = string.Empty;

    /// <summary>Client authentication secret of the subscription (base64url, 16 bytes).</summary>
    [Required]
    [StringLength(64)]
    public string Auth { get; init; } = string.Empty;
}

/// <summary>
/// Body of <c>POST /api/push/fajr-logged</c>. Tells the server only whether Fajr is logged
/// for a local date; nothing else about logging is sent.
/// </summary>
public sealed class FajrLoggedRequest
{
    /// <summary>Push service URL of the subscription.</summary>
    [Required]
    [StringLength(2048)]
    public string Endpoint { get; init; } = string.Empty;

    /// <summary>Client authentication secret of the subscription (base64url, 16 bytes).</summary>
    [Required]
    [StringLength(64)]
    public string Auth { get; init; } = string.Empty;

    /// <summary>Subscriber's local calendar date, <c>yyyy-MM-dd</c>.</summary>
    [Required]
    [StringLength(10)]
    [RegularExpression(@"^\d{4}-\d{2}-\d{2}$")]
    public string Date { get; init; } = string.Empty;

    /// <summary>True when Fajr is logged for <see cref="Date"/>.</summary>
    public bool Logged { get; init; }
}

/// <summary>Response of <c>GET /api/push/public-key</c>: the VAPID public key for <c>PushManager.subscribe</c>.</summary>
/// <param name="PublicKey">Base64url VAPID public key.</param>
public record PushPublicKeyResponse(string PublicKey);

/// <summary>Body of <c>POST /api/push/paused</c>: pauses or resumes without deleting the subscription row.</summary>
public sealed class PushPausedRequest
{
    [Required]
    [StringLength(2048)]
    public string Endpoint { get; init; } = string.Empty;

    [Required]
    [StringLength(64)]
    public string Auth { get; init; } = string.Empty;

    public bool Paused { get; init; }
}

/// <summary>Body of <c>POST /api/push/habit-logged</c>: records Fajr or azkar completion to skip redundant reminders.</summary>
public sealed class HabitLoggedRequest
{
    [Required]
    [StringLength(2048)]
    public string Endpoint { get; init; } = string.Empty;

    [Required]
    [StringLength(64)]
    public string Auth { get; init; } = string.Empty;

    [Required]
    [StringLength(10)]
    [RegularExpression(@"^\d{4}-\d{2}-\d{2}$")]
    public string Date { get; init; } = string.Empty;

    [Required]
    [StringLength(16)]
    [RegularExpression("^(fajr|azkar_am|azkar_pm)$")]
    public string Habit { get; init; } = string.Empty;

    public bool Logged { get; init; }
}

public sealed record NextReminderDto(string Key, string Label, DateTimeOffset At);

/// <summary>Diagnostic result returned by both test buttons and <c>POST /api/push/diagnostics</c>.</summary>
public sealed record PushDiagnosticResponse(
    string Path,
    int Status,
    string SubscriptionId,
    bool Paused = false,
    DateTimeOffset? ScheduledFor = null,
    DateTimeOffset? NextReminderAt = null,
    string? NextReminderLabel = null,
    string? LastSendStatus = null,
    DateTimeOffset? LastSendAt = null);

public sealed record PushDispatchResponse(bool Ran, int Sent);
