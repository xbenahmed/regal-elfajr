using Microsoft.EntityFrameworkCore;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Admin;
using RegalElfajr.Api.Features.Auth;

namespace RegalElfajr.Api.Features.Messages;

/// <summary>Sending (admins, all-or-nothing and scoped), the member inbox, and read marks.</summary>
public sealed class MessageService(AppDbContext db, TimeProvider time, MessagePushQueue pushes, ILogger<MessageService> log)
{
    public const int InboxDays = 60;
    public const int InboxMax = 50;
    public const int AdminPageSize = 30;
    public const int MaxReadIds = 100;

    public async Task<AuthResult<SendMessageResponse>> SendAsync(AdminScope scope, SendMessageRequest request, CancellationToken ct)
    {
        var body = request.Body.Trim();
        var title = string.IsNullOrWhiteSpace(request.Title) ? null : request.Title.Trim();
        if (body.Length is < 1 or > 500 || body.Any(c => char.IsControl(c) && c != '\n') || (title?.Any(char.IsControl) ?? false))
            return new AuthFailure(AuthCodes.InvalidInput);
        var kind = request.Kind == "encouragement" ? MessageKind.Encouragement : MessageKind.Admin;
        var now = time.GetUtcNow();

        switch (request.Target)
        {
            case "users":
            {
                var ids = request.UserIds.Distinct().ToList();
                if (ids.Count == 0) return new AuthFailure(AuthCodes.InvalidInput);
                if (ids.Count > 500) return new AuthFailure(AuthCodes.TooManyRecipients);
                var visible = await ScopeQueries.VisibleMembers(db, scope, ScopeFilter.All).Where(m => ids.Contains(m.UserId)).Select(m => m.UserId).ToListAsync(ct);
                if (visible.Count != ids.Count) return new AuthFailure(AuthCodes.OutOfScope); // one outsider: nothing is stored
                db.Messages.AddRange(ids.Select(id => New(id, null, kind, title, body, now, scope.UserId)));
                await db.SaveChangesAsync(ct);
                log.LogInformation("Audit: {Actor} sent a message to {Count} users", scope.UserId, ids.Count);
                pushes.Enqueue(new MessagePushJob(ids));
                return new SendMessageResponse { Messages = ids.Count, Recipients = ids.Count };
            }
            case "group":
            {
                if (request.GroupId is not { } groupId) return new AuthFailure(AuthCodes.InvalidInput);
                if (!scope.IsSuperAdmin && !scope.GroupIds.Contains(groupId)) return new AuthFailure(AuthCodes.OutOfScope);
                if (!await db.Groups.AnyAsync(g => g.Id == groupId && g.IsActive, ct)) return new AuthFailure(AuthCodes.OutOfScope);
                db.Messages.Add(New(null, groupId, kind, title, body, now, scope.UserId));
                await db.SaveChangesAsync(ct);
                var members = await db.GroupMembers.Where(m => m.GroupId == groupId).Select(m => m.UserId).ToListAsync(ct);
                log.LogInformation("Audit: {Actor} sent a message to group {Group}", scope.UserId, groupId);
                pushes.Enqueue(new MessagePushJob(members));
                return new SendMessageResponse { Messages = 1, Recipients = members.Count };
            }
            default: // all
            {
                if (!scope.IsSuperAdmin) return new AuthFailure(AuthCodes.OutOfScope);
                db.Messages.Add(New(null, null, kind, title, body, now, scope.UserId));
                await db.SaveChangesAsync(ct);
                log.LogInformation("Audit: {Actor} sent a broadcast", scope.UserId);
                pushes.Enqueue(new MessagePushJob(null));
                return new SendMessageResponse { Messages = 1, Recipients = await db.Users.CountAsync(ct) };
            }
        }
    }

    private static Message New(Guid? to, Guid? group, MessageKind kind, string? title, string body, DateTimeOffset now, Guid by) =>
        new() { ToUserId = to, GroupId = group, Kind = kind, Title = title, Body = body, CreatedAt = now, CreatedById = by };

    public async Task<PagedResponse<SentMessageDto>> SentAsync(AdminScope scope, Guid? groupId, int page, CancellationToken ct)
    {
        var mine = db.Messages.AsQueryable();
        var myGroups = scope.GroupIds.ToList();
        if (!scope.IsSuperAdmin)
            mine = mine.Where(m => m.CreatedById == scope.UserId || (m.GroupId != null && myGroups.Contains(m.GroupId.Value)));
        if (groupId is { } g) mine = mine.Where(m => m.GroupId == g);

        var total = await mine.CountAsync(ct);
        var rows = await mine.OrderByDescending(m => m.Id).Skip((Math.Max(1, page) - 1) * AdminPageSize).Take(AdminPageSize).ToListAsync(ct);
        var userIds = rows.SelectMany(m => new[] { m.ToUserId, m.CreatedById }).Where(x => x is not null).Select(x => x!.Value).Distinct().ToList();
        var names = await db.Users.Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);
        var groupIds = rows.Where(m => m.GroupId is not null).Select(m => m.GroupId!.Value).Distinct().ToList();
        var groupNames = await db.Groups.Where(x => groupIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Name, ct);
        var msgIds = rows.Select(m => m.Id).ToList();
        var reads = (await db.MessageReads.Where(r => msgIds.Contains(r.MessageId)).GroupBy(r => r.MessageId)
            .Select(x => new { x.Key, N = x.Count() }).ToListAsync(ct)).ToDictionary(x => x.Key, x => x.N);

        return new PagedResponse<SentMessageDto>
        {
            Total = total, Page = Math.Max(1, page), PageSize = AdminPageSize,
            Items = rows.Select(m => new SentMessageDto
            {
                Id = m.Id,
                Target = m.ToUserId is not null ? "user" : m.GroupId is not null ? "group" : "all",
                ToName = m.ToUserId is { } to ? names.GetValueOrDefault(to) : null,
                GroupName = m.GroupId is { } gid ? groupNames.GetValueOrDefault(gid) : null,
                Kind = m.Kind.ToString().ToLowerInvariant(), Title = m.Title, Body = m.Body, CreatedAt = m.CreatedAt,
                FromName = m.CreatedById is { } by ? names.GetValueOrDefault(by) ?? string.Empty : string.Empty,
                ReadCount = reads.GetValueOrDefault(m.Id),
            }).ToList(),
        };
    }

    /// <summary>Messages this user may see: his own, his current groups' (sent after he joined), and broadcasts.</summary>
    private async Task<List<Message>> VisibleToAsync(Guid userId, IReadOnlyCollection<long>? ids, CancellationToken ct)
    {
        var memberships = await (from m in db.GroupMembers join g in db.Groups on m.GroupId equals g.Id
                                 where m.UserId == userId && g.IsActive select new { m.GroupId, m.JoinedAt }).ToListAsync(ct);
        var groupIds = memberships.Select(m => m.GroupId).ToList();
        var query = db.Messages.Where(m => m.ToUserId == userId || (m.ToUserId == null && m.GroupId == null)
            || (m.GroupId != null && groupIds.Contains(m.GroupId.Value)));
        if (ids is not null) query = query.Where(m => ids.Contains(m.Id));
        var candidates = await query.OrderByDescending(m => m.Id).Take(400).ToListAsync(ct);
        var joined = memberships.ToDictionary(m => m.GroupId, m => m.JoinedAt);
        var cutoff = time.GetUtcNow().AddDays(-InboxDays);
        return candidates.Where(m => m.CreatedAt >= cutoff && (m.GroupId is null || m.CreatedAt >= joined[m.GroupId.Value])).ToList();
    }

    public async Task<InboxResponse> InboxAsync(Guid userId, CancellationToken ct)
    {
        var visible = (await VisibleToAsync(userId, null, ct)).Take(InboxMax).ToList();
        var ids = visible.Select(m => m.Id).ToList();
        var read = (await db.MessageReads.Where(r => r.UserId == userId && ids.Contains(r.MessageId)).Select(r => r.MessageId).ToListAsync(ct)).ToHashSet();
        var senders = visible.Where(m => m.CreatedById is not null).Select(m => m.CreatedById!.Value).Distinct().ToList();
        var names = await db.Users.Where(u => senders.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);
        var gids = visible.Where(m => m.GroupId is not null).Select(m => m.GroupId!.Value).Distinct().ToList();
        var groups = await db.Groups.Where(g => gids.Contains(g.Id)).ToDictionaryAsync(g => g.Id, g => g.Name, ct);
        return new InboxResponse
        {
            Unread = ids.Count(id => !read.Contains(id)),
            Items = visible.Select(m => new InboxMessageDto
            {
                Id = m.Id, Kind = m.Kind.ToString().ToLowerInvariant(), Title = m.Title, Body = m.Body, CreatedAt = m.CreatedAt,
                FromName = m.CreatedById is { } by ? names.GetValueOrDefault(by) : null,
                Group = m.GroupId is { } gid ? new MessageGroupRef { Id = gid, Name = groups.GetValueOrDefault(gid) ?? string.Empty } : null,
                Read = read.Contains(m.Id),
            }).ToList(),
        };
    }

    /// <summary>Marks messages read. Ids the user cannot see are ignored (no row is created).</summary>
    public async Task MarkReadAsync(Guid userId, List<long> ids, CancellationToken ct)
    {
        var distinct = ids.Distinct().ToList();
        var allowed = (await VisibleToAsync(userId, distinct, ct)).Select(m => m.Id).ToList();
        var already = (await db.MessageReads.Where(r => r.UserId == userId && allowed.Contains(r.MessageId)).Select(r => r.MessageId).ToListAsync(ct)).ToHashSet();
        var now = time.GetUtcNow();
        db.MessageReads.AddRange(allowed.Where(id => !already.Contains(id)).Select(id => new MessageRead { MessageId = id, UserId = userId, ReadAt = now }));
        await db.SaveChangesAsync(ct);
    }
}
