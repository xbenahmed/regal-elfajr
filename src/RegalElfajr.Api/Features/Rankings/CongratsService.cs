using Microsoft.EntityFrameworkCore;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Admin;
using RegalElfajr.Api.Features.Auth;
using RegalElfajr.Api.Features.Messages;

namespace RegalElfajr.Api.Features.Rankings;

/// <summary>Sends private idempotent congratulation messages to top-N winners of a finalized Hijri month.</summary>
public sealed class CongratsService(
    AppDbContext db,
    RankingService rankings,
    TimeProvider time,
    MessagePushQueue pushes,
    ILogger<CongratsService> logger)
{
    public async Task<(string? Error, SendCongratsResponse? Result)> SendAsync(
        AdminScope scope,
        int hy,
        int hm,
        Guid? groupId,
        CancellationToken ct = default)
    {
        if (groupId is null && !scope.IsSuperAdmin)
        {
            return (AuthCodes.OutOfScope, null);
        }

        string? groupName = null;
        var topN = RankingService.GlobalTopN;
        if (groupId is { } gid)
        {
            if (!scope.IsSuperAdmin && !scope.GroupIds.Contains(gid))
            {
                return (AuthCodes.OutOfScope, null);
            }
            var group = await db.Groups.AsNoTracking()
                .Where(g => g.Id == gid && g.IsActive)
                .Select(g => new { g.Name, g.CongratsTopN })
                .FirstOrDefaultAsync(ct);
            if (group is null)
            {
                return (AuthCodes.OutOfScope, null);
            }
            groupName = group.Name;
            topN = Math.Clamp(group.CongratsTopN, 0, RankingOrder.MaxRows);
        }

        var (err, info) = await rankings.ResolveMonthAsync(hy, hm, ct);
        if (err is not null || info is null)
        {
            return (err, null);
        }
        if (info.Status != "final")
        {
            return (AuthCodes.NotFinal, null);
        }

        var now = time.GetUtcNow();
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var candidateRows = await db.MonthlyRankings
            .Where(r => r.HijriYear == hy && r.HijriMonth == hm && r.GroupId == groupId && r.Rank <= topN)
            .OrderBy(r => r.Rank)
            .ThenBy(r => r.UserId)
            .ToListAsync(ct);

        if (groupId is { } currentGid)
        {
            var memberIds = (await db.GroupMembers.AsNoTracking()
                    .Where(m => m.GroupId == currentGid)
                    .Select(m => m.UserId)
                    .ToListAsync(ct))
                .ToHashSet();
            candidateRows = candidateRows.Where(r => memberIds.Contains(r.UserId)).ToList();
        }

        candidateRows = candidateRows.Take(RankingOrder.MaxRows).ToList();

        var alreadySent = candidateRows.Count(r => r.CongratsSentAt != null);
        var pending = candidateRows.Where(r => r.CongratsSentAt == null).ToList();
        if (pending.Count == 0)
        {
            await tx.CommitAsync(ct);
            return (null, new SendCongratsResponse { Sent = 0, AlreadySent = alreadySent });
        }

        var pendingUserIds = pending.Select(r => r.UserId).ToList();
        var names = await db.Users.AsNoTracking()
            .Where(u => pendingUserIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);

        var messages = new List<(MonthlyRanking Row, Message Msg)>(pending.Count);
        foreach (var row in pending)
        {
            var displayName = names.GetValueOrDefault(row.UserId, string.Empty);
            var body = groupId is null
                ? CongratsCopy.GlobalBody(hy, hm, row.Rank, row.FajrMosqueDays)
                : CongratsCopy.GroupBody(groupName!, hy, hm, row.Rank, row.FajrMosqueDays);
            var msg = new Message
            {
                ToUserId = row.UserId,
                GroupId = null,
                Kind = MessageKind.Congrats,
                Title = CongratsCopy.Title(displayName),
                Body = body,
                CreatedAt = now,
                CreatedById = scope.UserId,
                IsSystemMessage = true,
            };
            db.Messages.Add(msg);
            messages.Add((row, msg));
        }

        await db.SaveChangesAsync(ct);

        foreach (var (row, msg) in messages)
        {
            row.CongratsSentAt = now;
            row.CongratsMessageId = msg.Id;
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        pushes.Enqueue(new MessagePushJob(pendingUserIds));
        logger.LogInformation(
            "Audit: {Actor} sent {SentCount} congrats for {Hy}/{Hm} scope={Scope}",
            scope.UserId, pending.Count, hy, hm, groupId?.ToString() ?? "global");

        return (null, new SendCongratsResponse { Sent = pending.Count, AlreadySent = alreadySent });
    }
}
