using System.Globalization;
using Microsoft.EntityFrameworkCore;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;

namespace RegalElfajr.Api.Features.Admin;

/// <summary>
/// Admin read models. EVERY query starts from <see cref="ScopeQueries"/>; nothing here touches
/// <c>db.Users</c> or <c>db.DailyLogs</c> without going through the scope first.
/// Dates are plain dates (SQLite cannot order DateTimeOffset); aggregation of small result sets happens in memory.
/// </summary>
public sealed class AdminQueryService(AppDbContext db, TimeProvider time)
{
    public const int PageSize = 50;
    public const int ActiveWithinDays = 2;
    public const int MaxSpanDays = 31;
    public const int MaxAgeDays = 400;

    public DateOnly Today => EgyptTime.Today(time);

    /// <summary>Parses <c>from</c>/<c>to</c> (device-computed Hijri month range). Null result = invalid.</summary>
    public (DateOnly From, DateOnly To)? ParseRange(string? from, string? to)
    {
        var today = Today;
        if ((!string.IsNullOrEmpty(from) && Parse(from) is null) || (!string.IsNullOrEmpty(to) && Parse(to) is null)) return null;
        var f = Parse(from) ?? today.AddDays(-29);
        var t = Parse(to) ?? today;
        if (f > t || t.DayNumber - f.DayNumber + 1 > MaxSpanDays || t > today.AddDays(1) || f < today.AddDays(-MaxAgeDays)) return null;
        return (f, t);
    }

    private static DateOnly? Parse(string? s) =>
        DateOnly.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;

    public async Task<AdminMeDto> MeAsync(AdminScope scope, CancellationToken ct)
    {
        var name = await db.Users.Where(u => u.Id == scope.UserId).Select(u => u.DisplayName).FirstOrDefaultAsync(ct) ?? string.Empty;
        var groups = await ScopeQueries.VisibleGroups(db, scope).Where(g => g.IsActive).OrderBy(g => g.Name)
            .Select(g => new AdminGroupRef { Id = g.Id, Name = g.Name }).ToListAsync(ct);
        var full = scope.IsSuperAdmin;
        return new AdminMeDto
        {
            Capabilities = new AdminCapabilitiesDto
            {
                Broadcast = full,
                ManageTemplates = full,
                ManageAllGroups = full,
                ManageUsers = full,
                ManageReports = full,
                ManageSettings = full,
            },
            DisplayName = name,
            Groups = groups,
        };
    }

    public async Task<OverviewDto> OverviewAsync(AdminScope scope, ScopeFilter filter, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var today = Today;
        var members = await ScopeQueries.VisibleMembers(db, scope, filter).ToListAsync(ct);
        var ids = members.Select(m => m.UserId).ToList();

        var seriesFrom = today.AddDays(-29);
        var fajr = await ScopeQueries.VisibleLogs(db, scope, filter)
            .Where(l => l.HabitKey == HabitKeys.Fajr && l.Date >= (from < seriesFrom ? from : seriesFrom) && l.Date <= today)
            .Select(l => new { l.UserId, l.Date, l.Value }).ToListAsync(ct);

        var weekStart = today.AddDays(-6);
        var active7 = await ScopeQueries.VisibleLogs(db, scope, filter)
            .Where(l => l.Date >= weekStart && l.Date <= today).Select(l => l.UserId).Distinct().CountAsync(ct);

        var spanEnd = to < today ? to : today;
        double? rate = null;
        if (spanEnd >= from)
        {
            var usersWithLog = await ScopeQueries.VisibleLogs(db, scope, filter)
                .Where(l => l.Date >= from && l.Date <= spanEnd).Select(l => l.UserId).Distinct().CountAsync(ct);
            var elapsed = spanEnd.DayNumber - from.DayNumber + 1;
            var mosqueDays = fajr.Count(l => l.Value == 2 && l.Date >= from && l.Date <= spanEnd);
            if (usersWithLog > 0) rate = Math.Round((double)mosqueDays / (usersWithLog * elapsed), 4);
        }

        var created = await db.Users.Where(u => ids.Contains(u.Id)).Select(u => u.CreatedAt).ToListAsync(ct);
        var fromUtc = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var toUtc = new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var newInRange = created.Count(c => c >= fromUtc && c < toUtc);

        var inactive = await InactiveAsync(scope, filter, 3, ct);
        return new OverviewDto
        {
            Today = today,
            FajrMosqueToday = fajr.Count(l => l.Date == today && l.Value == 2),
            FajrHomeToday = fajr.Count(l => l.Date == today && l.Value == 1),
            ActiveUsers7d = active7,
            TotalUsers = members.Count,
            NewInRange = newInRange,
            MosqueRate = rate,
            InactiveCount = inactive.Total,
            Series = Enumerable.Range(0, 30).Select(i => seriesFrom.AddDays(i))
                .Select(d => new SeriesPointDto { Date = d, FajrMosque = fajr.Count(l => l.Date == d && l.Value == 2) }).ToList(),
        };
    }

    private async Task<Dictionary<Guid, DateOnly>> LastLogDatesAsync(AdminScope scope, ScopeFilter filter, CancellationToken ct) =>
        (await ScopeQueries.VisibleLogs(db, scope, filter).GroupBy(l => l.UserId)
            .Select(g => new { g.Key, Last = g.Max(l => l.Date) }).ToListAsync(ct)).ToDictionary(x => x.Key, x => x.Last);

    public async Task<InactiveResponse> InactiveAsync(AdminScope scope, ScopeFilter filter, int days, CancellationToken ct)
    {
        var today = Today;
        var members = await ScopeQueries.VisibleMembers(db, scope, filter).ToListAsync(ct);
        var ids = members.Select(m => m.UserId).ToList();
        var users = await db.Users.Where(u => ids.Contains(u.Id))
            .Select(u => new { u.Id, u.DisplayName, u.AvatarKey, u.CreatedAt }).ToDictionaryAsync(u => u.Id, ct);
        var last = await LastLogDatesAsync(scope, filter, ct);
        var groupNames = await GroupNamesAsync(scope, ids, ct);

        var rows = new List<InactiveRow>();
        foreach (var m in members)
        {
            if (!users.TryGetValue(m.UserId, out var u)) continue;
            var start = m.VisibleFrom ?? DateOnly.FromDateTime(u.CreatedAt.UtcDateTime);
            if (today.DayNumber - start.DayNumber < days) continue; // too new to be called inactive
            last.TryGetValue(m.UserId, out var lastDate);
            var has = last.ContainsKey(m.UserId);
            int? since = has ? today.DayNumber - lastDate.DayNumber : null;
            if (since is not null && since < days) continue;
            rows.Add(new InactiveRow
            {
                Id = m.UserId, DisplayName = u.DisplayName, AvatarKey = u.AvatarKey ?? "av1",
                Groups = groupNames.GetValueOrDefault(m.UserId, []),
                LastLogDate = has ? lastDate : null, DaysSince = since,
            });
        }
        var ordered = rows.OrderBy(r => r.DaysSince is null ? 0 : 1).ThenByDescending(r => r.DaysSince ?? 0).ThenBy(r => r.DisplayName).ToList();
        return new InactiveResponse { Total = ordered.Count, Items = ordered.Take(500).ToList() };
    }

    public async Task<PagedResponse<AdminUserRow>> UsersAsync(AdminScope scope, ScopeFilter filter, string? q, string status,
        DateOnly from, DateOnly to, int page, CancellationToken ct)
    {
        var today = Today;
        var members = await ScopeQueries.VisibleMembers(db, scope, filter).ToListAsync(ct);
        var ids = members.Select(m => m.UserId).ToList();
        var users = await db.Users.Where(u => ids.Contains(u.Id))
            .Select(u => new { u.Id, u.DisplayName, u.AvatarKey, u.Email, u.Governorate }).ToListAsync(ct);

        var query = q?.Trim();
        if (!string.IsNullOrEmpty(query))
        {
            users = users.Where(u => u.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase)
                || (scope.IsSuperAdmin && u.Email is not null && u.Email.Contains(query, StringComparison.OrdinalIgnoreCase))).ToList();
        }

        var last = await LastLogDatesAsync(scope, filter, ct);
        bool Active(Guid id) => last.TryGetValue(id, out var d) && d >= today.AddDays(-ActiveWithinDays);
        var filtered = users.Where(u => status switch { "active" => Active(u.Id), "stopped" => !Active(u.Id), _ => true })
            .OrderBy(u => u.DisplayName).ThenBy(u => u.Id).ToList();

        var pageUsers = filtered.Skip((Math.Max(1, page) - 1) * PageSize).Take(PageSize).ToList();
        var pageIds = pageUsers.Select(u => u.Id).ToList();
        var fajr = (await ScopeQueries.VisibleLogs(db, scope, filter).Where(l => l.HabitKey == HabitKeys.Fajr && pageIds.Contains(l.UserId))
            .Select(l => new { l.UserId, l.Date, l.Value }).ToListAsync(ct)).GroupBy(l => l.UserId).ToDictionary(g => g.Key, g => g.ToList());
        var groupNames = await GroupNamesAsync(scope, pageIds, ct);
        var visible = members.ToDictionary(m => m.UserId);
        var spanEnd = to < today ? to : today;
        var daysInRange = Math.Max(0, spanEnd.DayNumber - from.DayNumber + 1);

        var items = pageUsers.Select(u =>
        {
            var mine = fajr.GetValueOrDefault(u.Id) ?? [];
            var byDate = mine.ToDictionary(l => l.Date, l => l.Value);
            return new AdminUserRow
            {
                Id = u.Id, DisplayName = u.DisplayName, AvatarKey = u.AvatarKey ?? "av1",
                Email = scope.IsSuperAdmin ? u.Email : null,
                Groups = groupNames.GetValueOrDefault(u.Id, []),
                Governorate = u.Governorate,
                CurrentStreak = FajrStats.CurrentStreak(byDate, today, visible[u.Id].VisibleFrom),
                FajrMosqueDays = mine.Count(l => l.Value == 2 && l.Date >= from && l.Date <= spanEnd),
                DaysInRange = daysInRange,
                LastLogDate = last.TryGetValue(u.Id, out var d) ? d : null,
                Status = Active(u.Id) ? "active" : "stopped",
            };
        }).ToList();
        return new PagedResponse<AdminUserRow> { Items = items, Total = filtered.Count, Page = Math.Max(1, page), PageSize = PageSize };
    }

    /// <summary>The report of one user, or null when the admin may not see him (indistinguishable from "does not exist").</summary>
    public async Task<UserReportDto?> ReportAsync(AdminScope scope, Guid userId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var member = await ScopeQueries.FindVisibleAsync(db, scope, userId, ct);
        if (member is null) return null;

        var user = await db.Users.Where(u => u.Id == userId)
            .Select(u => new { u.Id, u.DisplayName, u.AvatarKey, u.Email, u.Governorate }).FirstAsync(ct);
        var habits = await db.UserHabits.Where(h => h.UserId == userId && h.Enabled).ToListAsync(ct);
        var logs = ScopeQueries.VisibleLogs(db, scope, ScopeFilter.All).Where(l => l.UserId == userId);
        var inRange = await logs.Where(l => l.Date >= from && l.Date <= to).OrderBy(l => l.Date).ThenBy(l => l.HabitKey)
            .Select(l => new ReportLogDto { Date = l.Date, HabitKey = l.HabitKey, Value = l.Value }).ToListAsync(ct);
        var fajr = (await logs.Where(l => l.HabitKey == HabitKeys.Fajr).Select(l => new { l.Date, l.Value }).ToListAsync(ct))
            .ToDictionary(l => l.Date, l => l.Value);
        var last = await logs.Select(l => (DateOnly?)l.Date).MaxAsync(ct);
        var groupNames = await GroupNamesAsync(scope, [userId], ct);

        return new UserReportDto
        {
            User = new ReportUserDto
            {
                Id = user.Id, DisplayName = user.DisplayName, AvatarKey = user.AvatarKey ?? "av1",
                Email = scope.IsSuperAdmin ? user.Email : null, Governorate = user.Governorate,
                Groups = groupNames.GetValueOrDefault(userId, []),
                QuranGoal = habits.FirstOrDefault(h => h.HabitKey == HabitKeys.Quran)?.DailyTarget ?? 5,
                EnabledHabits = [.. habits.Select(h => h.HabitKey)],
            },
            VisibleFrom = member.VisibleFrom,
            Logs = inRange,
            CurrentStreak = FajrStats.CurrentStreak(fajr, Today, member.VisibleFrom),
            LastLogDate = last,
        };
    }

    /// <summary>Group names per user, limited to the groups the admin may see (admin A never learns about group B).</summary>
    private async Task<Dictionary<Guid, List<string>>> GroupNamesAsync(AdminScope scope, List<Guid> userIds, CancellationToken ct)
    {
        var visible = ScopeQueries.VisibleGroups(db, scope).Where(g => g.IsActive);
        var rows = await (from m in db.GroupMembers
                          join g in visible on m.GroupId equals g.Id
                          where userIds.Contains(m.UserId)
                          select new { m.UserId, g.Name }).ToListAsync(ct);
        return rows.GroupBy(r => r.UserId).ToDictionary(g => g.Key, g => g.Select(r => r.Name).Order().ToList());
    }
}
