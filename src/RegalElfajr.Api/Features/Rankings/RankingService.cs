using Microsoft.EntityFrameworkCore;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Admin;
using RegalElfajr.Api.Features.Auth;
using RegalElfajr.Api.Features.Messages;

namespace RegalElfajr.Api.Features.Rankings;

/// <summary>Reads live, closing, and finalized monthly leaderboards and user standings with Decision 7/8 privacy.</summary>
public sealed class RankingService(
    AppDbContext db,
    RankingCalendar calendar,
    LeaderboardCache cache,
    IRankingFinalizer finalizer,
    TimeProvider time,
    RankingLedgerCounter counter,
    RecipientTokenService recipientTokens)
{
    public const int GlobalTopN = 100;

    private sealed record UserProjection(Guid Id, string DisplayName, string? AvatarKey, bool ShowOnLeaderboard);

    public async Task<(string? Error, LeaderboardDto? Board)> GlobalAsync(
        int? hy,
        int? hm,
        Guid viewerId,
        CancellationToken ct = default)
    {
        var (err, info) = await ResolveAndFinalizeIfDueAsync(hy, hm, ct);
        if (err is not null || info is null)
        {
            return (err, null);
        }

        var ranked = await GetRankedRowsAsync(info, groupId: null, memberJoinedOn: null, ct);
        var top = RankingOrder.Top(ranked, GlobalTopN);
        var meRow = ranked.FirstOrDefault(r => r.UserId == viewerId);
        var profiles = await LoadProfilesAsync(top.Select(r => r.UserId).Append(viewerId), ct);

        return (null, new LeaderboardDto
        {
            Month = info.ToDto(),
            Scope = "global",
            Group = null,
            TopN = GlobalTopN,
            RankedCount = ranked.Length,
            MemberCount = null,
            Items = MapItems(top, profiles, viewerId),
            Me = MapMe(meRow, profiles.GetValueOrDefault(viewerId)),
        });
    }

    public async Task<(string? Error, LeaderboardDto? Board)> GroupAsync(
        Guid groupId,
        int? hy,
        int? hm,
        Guid viewerId,
        CancellationToken ct = default)
    {
        var group = await db.Groups.AsNoTracking()
            .Where(g => g.Id == groupId && g.IsActive)
            .Select(g => new { g.Id, g.Name, g.CongratsTopN })
            .FirstOrDefaultAsync(ct);
        if (group is null)
        {
            return ("group_not_found", null);
        }

        var members = await db.GroupMembers.AsNoTracking()
            .Where(m => m.GroupId == groupId)
            .Select(m => new { m.UserId, m.JoinedOn })
            .ToListAsync(ct);
        if (members.All(m => m.UserId != viewerId))
        {
            return ("group_not_found", null);
        }

        var (err, info) = await ResolveAndFinalizeIfDueAsync(hy, hm, ct);
        if (err is not null || info is null)
        {
            return (err, null);
        }

        var joinedMap = members.ToDictionary(m => m.UserId, m => m.JoinedOn);
        var ranked = await GetRankedRowsAsync(info, groupId, joinedMap, ct);
        var top = RankingOrder.Top(ranked, group.CongratsTopN);
        var meRow = ranked.FirstOrDefault(r => r.UserId == viewerId);
        var profiles = await LoadProfilesAsync(top.Select(r => r.UserId).Append(viewerId), ct);

        return (null, new LeaderboardDto
        {
            Month = info.ToDto(),
            Scope = "group",
            Group = new BoardGroupDto { Id = group.Id, Name = group.Name },
            TopN = group.CongratsTopN,
            RankedCount = ranked.Length,
            MemberCount = members.Count,
            Items = MapItems(top, profiles, viewerId, group.Id, info.Hy, info.Hm),
            Me = MapMe(meRow, profiles.GetValueOrDefault(viewerId)),
        });
    }

    public async Task<(string? Error, MyRanksDto? Mine)> MineAsync(
        int? hy,
        int? hm,
        Guid userId,
        CancellationToken ct = default)
    {
        var (err, info) = await ResolveAndFinalizeIfDueAsync(hy, hm, ct);
        if (err is not null || info is null)
        {
            return (err, null);
        }

        var hidden = !(await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.ShowOnLeaderboard)
            .FirstOrDefaultAsync(ct));

        var globalRanked = await GetRankedRowsAsync(info, groupId: null, memberJoinedOn: null, ct);
        var myGlobal = globalRanked.FirstOrDefault(r => r.UserId == userId);

        var myGroups = await (
                from m in db.GroupMembers.AsNoTracking()
                join g in db.Groups.AsNoTracking() on m.GroupId equals g.Id
                where m.UserId == userId && g.IsActive
                select new { m.GroupId, m.JoinedOn })
            .ToListAsync(ct);

        var groupDtos = new List<MyGroupRankDto>(myGroups.Count);
        if (myGroups.Count > 0)
        {
            var groupIds = myGroups.Select(g => g.GroupId).ToList();
            var allMembers = await db.GroupMembers.AsNoTracking()
                .Where(m => groupIds.Contains(m.GroupId))
                .Select(m => new { m.GroupId, m.UserId, m.JoinedOn })
                .ToListAsync(ct);
            var membersByGroup = allMembers
                .GroupBy(m => m.GroupId)
                .ToDictionary(g => g.Key, g => g.ToDictionary(x => x.UserId, x => x.JoinedOn));

            MonthLedger? ledger = info.Status == "final" ? null : await GetOrBuildLedgerAsync(info, ct);

            foreach (var mg in myGroups)
            {
                var joined = membersByGroup.GetValueOrDefault(mg.GroupId) ?? new Dictionary<Guid, DateOnly>();
                RankedRow? myRow;
                if (info.Status == "final")
                {
                    myRow = await db.MonthlyRankings.AsNoTracking()
                        .Where(r => r.HijriYear == info.Hy && r.HijriMonth == info.Hm && r.GroupId == mg.GroupId && r.UserId == userId)
                        .Select(r => new RankedRow(r.Rank, r.UserId, r.FajrMosqueDays, r.Points, r.LongestStreak))
                        .FirstOrDefaultAsync(ct);
                }
                else
                {
                    var rows = RankGroupFromLedger(ledger!, joined);
                    myRow = rows.FirstOrDefault(r => r.UserId == userId);
                }

                groupDtos.Add(new MyGroupRankDto
                {
                    GroupId = mg.GroupId,
                    Rank = myRow?.Rank,
                    MemberCount = joined.Count,
                    FajrMosqueDays = myRow?.FajrMosqueDays ?? 0,
                });
            }
        }

        var honor = await LoadLatestHonorAsync(userId, ct);

        return (null, new MyRanksDto
        {
            Month = info.ToDto(),
            Hidden = hidden,
            Global = myGlobal is null ? null : new MyGlobalRankDto { Rank = myGlobal.Rank, FajrMosqueDays = myGlobal.FajrMosqueDays },
            Groups = groupDtos,
            Honor = honor,
        });
    }

    /// <summary>Builds or reads the ledger and returns all ranked rows for live computation or snapshot finalization.</summary>
    public async Task<RankedRow[]> ListAllLiveAsync(
        RankingMonthInfo info,
        IReadOnlyDictionary<Guid, DateOnly>? memberJoinedOn = null,
        CancellationToken ct = default)
    {
        var ledger = await GetOrBuildLedgerAsync(info, ct);
        return memberJoinedOn is null
            ? ledger.GlobalRanked
            : RankGroupFromLedger(ledger, memberJoinedOn);
    }

    public async Task<MonthLedger> GetOrBuildLedgerAsync(RankingMonthInfo info, CancellationToken ct = default)
    {
        var key = $"{LeaderboardCache.GlobalKey(info.Hy, info.Hm)}:{info.From:yyyy-MM-dd}";
        return await cache.GetOrCreateAsync(key, async token =>
        {
            counter.Increment();
            return await MonthLedger.BuildAsync(db, info.From, info.To, info.Offset, EgyptTime.Today(time), token);
        }, ct);
    }

    public Task<(string? Error, RankingMonthInfo? Month)> ResolveMonthAsync(int? hy, int? hm, CancellationToken ct = default) =>
        ResolveAndFinalizeIfDueAsync(hy, hm, ct);

    public async Task<(string? Error, AdminRankingDto? Board)> AdminBoardAsync(
        AdminScope scope,
        Guid? groupId,
        int hy,
        int hm,
        CancellationToken ct = default)
    {
        if (groupId is null && !scope.IsSuperAdmin)
        {
            return (AuthCodes.OutOfScope, null);
        }

        AdminGroupRef? groupDto = null;
        var topN = GlobalTopN;
        Dictionary<Guid, DateOnly>? joinedMap = null;

        if (groupId is { } gid)
        {
            if (!scope.IsSuperAdmin && !scope.GroupIds.Contains(gid))
            {
                return (AuthCodes.OutOfScope, null);
            }
            var group = await db.Groups.AsNoTracking()
                .Where(g => g.Id == gid && g.IsActive)
                .Select(g => new { g.Id, g.Name, g.CongratsTopN })
                .FirstOrDefaultAsync(ct);
            if (group is null)
            {
                return (AuthCodes.OutOfScope, null);
            }
            groupDto = new AdminGroupRef { Id = group.Id, Name = group.Name };
            topN = group.CongratsTopN;
            joinedMap = await db.GroupMembers.AsNoTracking()
                .Where(m => m.GroupId == gid)
                .ToDictionaryAsync(m => m.UserId, m => m.JoinedOn, ct);
        }

        var (err, info) = await ResolveAndFinalizeIfDueAsync(hy, hm, ct);
        if (err is not null || info is null)
        {
            return (err, null);
        }

        var ranked = await GetRankedRowsAsync(info, groupId, joinedMap, ct);
        var top = RankingOrder.Top(ranked, topN);
        var profiles = await LoadProfilesAsync(top.Select(r => r.UserId), ct);

        var congratsByUser = new Dictionary<Guid, (DateTimeOffset? SentAt, long? MessageId)>();
        var readMessageIds = new HashSet<long>();
        if (info.Status == "final" && top.Count > 0)
        {
            var topUserIds = top.Select(r => r.UserId).ToList();
            var snaps = await db.MonthlyRankings.AsNoTracking()
                .Where(r => r.HijriYear == info.Hy && r.HijriMonth == info.Hm && r.GroupId == groupId && topUserIds.Contains(r.UserId))
                .Select(r => new { r.UserId, r.CongratsSentAt, r.CongratsMessageId })
                .ToListAsync(ct);
            foreach (var s in snaps)
            {
                congratsByUser[s.UserId] = (s.CongratsSentAt, s.CongratsMessageId);
            }

            var msgIds = snaps.Where(s => s.CongratsMessageId != null).Select(s => s.CongratsMessageId!.Value).Distinct().ToList();
            if (msgIds.Count > 0)
            {
                readMessageIds = (await db.MessageReads.AsNoTracking()
                        .Where(r => msgIds.Contains(r.MessageId))
                        .Select(r => r.MessageId)
                        .ToListAsync(ct))
                    .ToHashSet();
            }
        }

        var items = new List<AdminRankingRowDto>(top.Count);
        var sentCount = 0;
        var readCount = 0;
        foreach (var r in top)
        {
            profiles.TryGetValue(r.UserId, out var user);
            congratsByUser.TryGetValue(r.UserId, out var c);
            var isRead = c.MessageId is { } mid && readMessageIds.Contains(mid);
            if (c.SentAt != null) sentCount++;
            if (isRead) readCount++;
            items.Add(new AdminRankingRowDto
            {
                Rank = r.Rank,
                UserId = r.UserId,
                DisplayName = user?.DisplayName ?? string.Empty,
                AvatarKey = user?.AvatarKey ?? AvatarKeys.All[0],
                Hidden = !(user?.ShowOnLeaderboard ?? false),
                FajrMosqueDays = r.FajrMosqueDays,
                Points = r.Points,
                LongestStreak = r.LongestStreak,
                CongratsSentAt = c.SentAt,
                Read = isRead,
            });
        }

        return (null, new AdminRankingDto
        {
            Month = info.ToDto(),
            Scope = groupId is null ? "global" : "group",
            Group = groupDto,
            TopN = topN,
            RankedCount = ranked.Length,
            CanSend = info.Status == "final",
            SentCount = sentCount,
            ReadCount = readCount,
            Items = items,
        });
    }

    private async Task<(string? Error, RankingMonthInfo? Month)> ResolveAndFinalizeIfDueAsync(
        int? hy,
        int? hm,
        CancellationToken ct)
    {
        var (err, info) = await calendar.ResolveAsync(hy, hm, ct);
        if (err == "unavailable")
        {
            return ("month_unavailable", null);
        }
        if (err is not null || info is null)
        {
            return (err, null);
        }

        if (info.Status == "closing" && time.GetUtcNow() >= info.FinalizesAt)
        {
            if (await finalizer.EnsureFinalizedAsync(info.Hy, info.Hm, ct))
            {
                info = await calendar.GetMonthAsync(info.Hy, info.Hm, ct);
            }
        }
        return (null, info);
    }

    private async Task<RankedRow[]> GetRankedRowsAsync(
        RankingMonthInfo info,
        Guid? groupId,
        IReadOnlyDictionary<Guid, DateOnly>? memberJoinedOn,
        CancellationToken ct)
    {
        if (info.Status != "final")
        {
            return await ListAllLiveAsync(info, memberJoinedOn, ct);
        }

        var rows = await db.MonthlyRankings.AsNoTracking()
            .Where(r => r.HijriYear == info.Hy && r.HijriMonth == info.Hm && r.GroupId == groupId)
            .OrderBy(r => r.Rank)
            .ThenBy(r => r.UserId)
            .Select(r => new RankedRow(r.Rank, r.UserId, r.FajrMosqueDays, r.Points, r.LongestStreak))
            .ToListAsync(ct);

        if (groupId is not null && memberJoinedOn is not null)
        {
            // Decision 8: members who left disappear immediately from final group boards; stored ranks stay unchanged.
            return rows.Where(r => memberJoinedOn.ContainsKey(r.UserId)).ToArray();
        }

        return rows.ToArray();
    }

    private static RankedRow[] RankGroupFromLedger(MonthLedger ledger, IReadOnlyDictionary<Guid, DateOnly> memberJoinedOn)
    {
        var stats = new List<UserMonthStats>(memberJoinedOn.Count);
        foreach (var (uid, joinedOn) in memberJoinedOn)
        {
            var s = ledger.StatsFor(uid, joinedOn);
            stats.Add(new UserMonthStats(uid, s.FajrMosqueDays, s.Points, s.LongestStreak));
        }
        return RankingOrder.Rank(stats);
    }

    private async Task<Dictionary<Guid, UserProjection>> LoadProfilesAsync(IEnumerable<Guid> userIds, CancellationToken ct)
    {
        var ids = userIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, UserProjection>();
        }
        return await db.Users.AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .Select(u => new UserProjection(u.Id, u.DisplayName, u.AvatarKey, u.ShowOnLeaderboard))
            .ToDictionaryAsync(u => u.Id, ct);
    }

    private List<LeaderboardItemDto> MapItems(
        IReadOnlyList<RankedRow> rows,
        IReadOnlyDictionary<Guid, UserProjection> profiles,
        Guid viewerId,
        Guid? groupId = null,
        int? hy = null,
        int? hm = null)
    {
        var items = new List<LeaderboardItemDto>(rows.Count);
        foreach (var r in rows)
        {
            var isMe = r.UserId == viewerId;
            profiles.TryGetValue(r.UserId, out var user);
            var visible = isMe || (user?.ShowOnLeaderboard ?? false);
            var token = !isMe && groupId is { } gid && hy is { } y && hm is { } m
                ? recipientTokens.Protect(gid, y, m, r.UserId)
                : null;
            items.Add(new LeaderboardItemDto
            {
                Rank = r.Rank,
                DisplayName = visible ? user?.DisplayName : null,
                AvatarKey = visible ? (user?.AvatarKey ?? AvatarKeys.All[0]) : null,
                FajrMosqueDays = r.FajrMosqueDays,
                IsMe = isMe,
                RecipientToken = token,
            });
        }
        return items;
    }

    private static MyStandingDto? MapMe(RankedRow? meRow, UserProjection? profile) => meRow is null
        ? null
        : new MyStandingDto
        {
            Rank = meRow.Rank,
            FajrMosqueDays = meRow.FajrMosqueDays,
            Points = meRow.Points,
            LongestStreak = meRow.LongestStreak,
            Hidden = !(profile?.ShowOnLeaderboard ?? true),
        };

    private async Task<HonorDto?> LoadLatestHonorAsync(Guid userId, CancellationToken ct)
    {
        var latestFinal = await db.RankingMonths.AsNoTracking()
            .OrderByDescending(m => m.HijriYear)
            .ThenByDescending(m => m.HijriMonth)
            .Select(m => new { m.HijriYear, m.HijriMonth })
            .FirstOrDefaultAsync(ct);
        if (latestFinal is null)
        {
            return null;
        }

        // Load congratulated rows for the viewer in the latest final month (never comparing DateTimeOffset in SQL for SQLite).
        var honors = await (
                from r in db.MonthlyRankings.AsNoTracking()
                join g in db.Groups.AsNoTracking() on r.GroupId equals g.Id into gj
                from g in gj.DefaultIfEmpty()
                where r.HijriYear == latestFinal.HijriYear
                    && r.HijriMonth == latestFinal.HijriMonth
                    && r.UserId == userId
                    && r.CongratsSentAt != null
                select new
                {
                    r.GroupId,
                    GroupName = g != null ? g.Name : null,
                    r.Rank,
                    r.FajrMosqueDays,
                    r.CongratsSentAt,
                })
            .ToListAsync(ct);

        if (honors.Count == 0)
        {
            return null;
        }

        var chosen = honors.FirstOrDefault(h => h.GroupId is null)
            ?? honors.OrderBy(h => h.Rank).ThenBy(h => h.GroupId).First();

        return new HonorDto
        {
            Hy = latestFinal.HijriYear,
            Hm = latestFinal.HijriMonth,
            Kind = chosen.GroupId is null ? "global" : "group",
            GroupName = chosen.GroupName,
            Rank = chosen.Rank,
            FajrMosqueDays = chosen.FajrMosqueDays,
            SentAt = chosen.CongratsSentAt!.Value,
        };
    }
}
