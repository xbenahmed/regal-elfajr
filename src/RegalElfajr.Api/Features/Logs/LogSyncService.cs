using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Auth;
using RegalElfajr.Api.Features.Rankings;

namespace RegalElfajr.Api.Features.Logs;

public enum SyncStatus { Ok, NoUser, Conflict }

public readonly record struct SyncResult(SyncStatus Status, SyncResponse? Response);

/// <summary>
/// One sync: push changed logs (and the profile when dirty), pull rows changed since a per-user cursor.
/// Last write wins per (date, habit) on the device edit time; a replay changes nothing.
/// Every call is one SaveChanges; the user's ConcurrencyStamp is renewed whenever the version counter moves,
/// so two devices syncing at once conflict and retry instead of sharing a version.
/// </summary>
public sealed class LogSyncService(
    AppDbContext db,
    TimeProvider time,
    IOptions<SyncOptions> options,
    AppSettingsService settings,
    MonthlyUserStatService? monthlyStats = null)
{
    private const int Attempts = 3;

    public async Task<SyncResult> SyncAsync(Guid userId, SyncRequest request, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            db.ChangeTracker.Clear();
            try
            {
                return await TryOnceAsync(userId, request, ct);
            }
            catch (Exception e) when (e is DbUpdateConcurrencyException or DbUpdateException)
            {
                if (attempt >= Attempts) return new SyncResult(SyncStatus.Conflict, null);
            }
        }
    }

    private async Task<SyncResult> TryOnceAsync(Guid userId, SyncRequest request, CancellationToken ct)
    {
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null) return new SyncResult(SyncStatus.NoUser, null);

        var now = time.GetUtcNow();
        var zone = SyncRules.ZoneOf(request.TimeZone);
        var startVersion = user.SyncVersion;

        long cursor = 0;
        if (long.TryParse(request.Cursor, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) && parsed <= user.SyncVersion)
            cursor = parsed; // a cursor above the counter (restored database) means a full resync

        var rejected = new List<RejectedLogDto>();
        var losers = await ApplyLogsAsync(user, request.Logs, now, zone, rejected, ct);
        var profileRejected = await ApplyProfileAsync(user, request.Profile, now, ct);

        var logsChanged = user.SyncVersion != startVersion;
        if (logsChanged || db.ChangeTracker.HasChanges())
        {
            user.ConcurrencyStamp = Guid.NewGuid().ToString();
            await db.SaveChangesAsync(ct);
        }

        if (logsChanged && monthlyStats is not null && request.Logs.Count > 0)
        {
            var touchedDates = new List<DateOnly>(request.Logs.Count);
            foreach (var l in request.Logs)
            {
                if (DateOnly.TryParseExact(l.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
                    touchedDates.Add(d);
            }
            if (touchedDates.Count > 0)
                await monthlyStats.RecomputeForUserDatesAsync(userId, touchedDates, ct);
        }

        var pageSize = Math.Max(1, options.Value.PageSize);
        var rows = await db.DailyLogs.AsNoTracking()
            .Where(l => l.UserId == userId && l.Version > cursor)
            .OrderBy(l => l.Version).Take(pageSize + 1).ToListAsync(ct);
        var hasMore = rows.Count > pageSize;
        if (hasMore) rows.RemoveAt(rows.Count - 1);
        var newCursor = hasMore ? rows[^1].Version : user.SyncVersion;

        var seen = rows.Select(r => (r.Date, r.HabitKey)).ToHashSet();
        var logs = rows.Select(ToDto).ToList();
        logs.AddRange(losers.Where(l => !seen.Contains((l.Date, l.HabitKey))).Select(ToDto));

        var habits = await db.UserHabits.AsNoTracking().Where(h => h.UserId == userId).ToListAsync(ct);
        var hijriOffset = await settings.GetHijriOffsetAsync(ct);
        return new SyncResult(SyncStatus.Ok, new SyncResponse
        {
            Cursor = newCursor.ToString(CultureInfo.InvariantCulture),
            HasMore = hasMore,
            ProfileRejected = profileRejected,
            Profile = ProfileMapper.ToDto(user, habits),
            HijriOffset = hijriOffset,
            Logs = logs,
            Rejected = rejected,
        });
    }

    /// <summary>Applies the pushed logs. Returns the server rows for keys that lost last-write-wins.</summary>
    private async Task<List<DailyLog>> ApplyLogsAsync(AppUser user, List<SyncLogDto> pushed, DateTimeOffset now,
        TimeZoneInfo zone, List<RejectedLogDto> rejected, CancellationToken ct)
    {
        var losers = new List<DailyLog>();
        var accepted = new Dictionary<(DateOnly, string), (SyncLogDto Dto, DateTimeOffset Stored)>();

        foreach (var dto in pushed)
        {
            if (!DateOnly.TryParseExact(dto.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                rejected.Add(new RejectedLogDto { Date = dto.Date, HabitKey = dto.HabitKey, Reason = SyncRules.Reason(LogCheck.Window) });
                continue;
            }
            var check = SyncRules.Check(date, dto.HabitKey, dto.Value, dto.UpdatedAt, now, zone, out var stored);
            if (check != LogCheck.Ok)
            {
                rejected.Add(new RejectedLogDto { Date = dto.Date, HabitKey = dto.HabitKey, Reason = SyncRules.Reason(check) });
                continue;
            }
            var key = (date, dto.HabitKey);
            if (!accepted.TryGetValue(key, out var current) || stored >= current.Stored) accepted[key] = (dto, stored);
        }
        if (accepted.Count == 0) return losers;

        var dates = accepted.Keys.Select(k => k.Item1).Distinct().ToList();
        var existing = (await db.DailyLogs.Where(l => l.UserId == user.Id && dates.Contains(l.Date)).ToListAsync(ct))
            .ToDictionary(l => (l.Date, l.HabitKey));

        foreach (var (key, (dto, stored)) in accepted)
        {
            if (!existing.TryGetValue(key, out var row))
            {
                db.DailyLogs.Add(new DailyLog
                {
                    UserId = user.Id, Date = key.Item1, HabitKey = key.Item2, Value = dto.Value,
                    UpdatedAt = stored, Version = ++user.SyncVersion,
                });
            }
            else if (stored > row.UpdatedAt)
            {
                row.Value = dto.Value;
                row.UpdatedAt = stored;
                row.Version = ++user.SyncVersion;
            }
            else if (stored < row.UpdatedAt)
            {
                losers.Add(row); // the device is behind: send it the winning row
            }
        }
        return losers;
    }

    /// <summary>Applies a dirty profile when it is newer. Returns true when it was invalid and ignored.</summary>
    private async Task<bool> ApplyProfileAsync(AppUser user, ProfileUpdate? update, DateTimeOffset now, CancellationToken ct)
    {
        if (update is null) return false;
        var input = new ProfileInput
        {
            DisplayName = update.DisplayName, AvatarKey = update.AvatarKey, Governorate = update.Governorate,
            EnabledHabits = update.EnabledHabits, QuranGoal = update.QuranGoal, ShowOnLeaderboard = update.ShowOnLeaderboard,
            Theme = update.Theme,
            AllowEncouragement = update.AllowEncouragement,
            ZikrSize = update.ZikrSize,
            OnboardedAt = update.OnboardedAt,
        };
        if (!ProfileRules.IsValid(input)) return true;

        var clamped = update.UpdatedAt > now + SyncRules.ClockSkew ? now + SyncRules.ClockSkew : update.UpdatedAt;
        var stamp = new DateTimeOffset(clamped.UtcDateTime.Ticks - clamped.UtcDateTime.Ticks % TimeSpan.TicksPerMillisecond, TimeSpan.Zero);
        if (stamp <= user.SettingsUpdatedAt) return false;

        user.DisplayName = ProfileRules.CleanName(input.DisplayName)!;
        user.AvatarKey = input.AvatarKey;
        user.Governorate = input.Governorate;
        user.ShowOnLeaderboard = input.ShowOnLeaderboard!.Value;
        if (input.Theme is not null) user.Theme = input.Theme;
        if (input.AllowEncouragement is not null) user.AllowEncouragement = input.AllowEncouragement.Value;
        if (input.ZikrSize is not null) user.ZikrSize = input.ZikrSize.Value;
        if (input.OnboardedAt is not null && user.OnboardedAt is null) user.OnboardedAt = input.OnboardedAt.Value;
        user.SettingsUpdatedAt = stamp;

        var habits = await db.UserHabits.Where(h => h.UserId == user.Id).ToListAsync(ct);
        foreach (var habit in habits.Where(h => !input.EnabledHabits.Contains(h.HabitKey))) db.UserHabits.Remove(habit);
        foreach (var key in input.EnabledHabits)
        {
            var target = key == HabitKeys.Quran ? input.QuranGoal : (int?)null;
            var habit = habits.FirstOrDefault(h => h.HabitKey == key);
            if (habit is null) db.UserHabits.Add(new UserHabit { UserId = user.Id, HabitKey = key, Enabled = true, DailyTarget = target });
            else { habit.Enabled = true; habit.DailyTarget = target; }
        }
        return false;
    }

    private static SyncLogDto ToDto(DailyLog l) => new()
    {
        Date = l.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        HabitKey = l.HabitKey,
        Value = l.Value,
        UpdatedAt = l.UpdatedAt.ToUniversalTime(),
    };
}
