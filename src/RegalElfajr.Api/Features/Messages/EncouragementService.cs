using Microsoft.EntityFrameworkCore;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Admin;
using RegalElfajr.Api.Features.Auth;
using RegalElfajr.Api.Features.Rankings;

namespace RegalElfajr.Api.Features.Messages;

/// <summary>
/// Anonymous template-only encouragement for members and group admins.
/// No free text is ever accepted here; daily limits and opt-out are enforced server-side.
/// </summary>
public sealed class EncouragementService(
    AppDbContext db,
    TimeProvider time,
    RecipientTokenService tokens,
    RankingCalendar calendar,
    MessagePushQueue pushes,
    ILogger<EncouragementService> log)
{
    public const int MaxPerSenderPerDay = 10;
    public const int MaxPerPairPerDay = 1;
    public const string AnonymousPrefix = "وصلك تشجيع من صديق في مجموعتك: ";

    public Task<List<EncouragementTemplateDto>> ListActiveAsync(CancellationToken ct) =>
        db.EncouragementTemplates.AsNoTracking()
            .Where(t => t.IsActive)
            .OrderBy(t => t.SortOrder).ThenBy(t => t.Id)
            .Select(t => new EncouragementTemplateDto { Id = t.Id, Category = t.Category, Text = t.Text, IsActive = t.IsActive, SortOrder = t.SortOrder })
            .ToListAsync(ct);

    public Task<List<EncouragementTemplateDto>> ListAllAsync(CancellationToken ct) =>
        db.EncouragementTemplates.AsNoTracking()
            .OrderBy(t => t.SortOrder).ThenBy(t => t.Id)
            .Select(t => new EncouragementTemplateDto { Id = t.Id, Category = t.Category, Text = t.Text, IsActive = t.IsActive, SortOrder = t.SortOrder })
            .ToListAsync(ct);

    public async Task<AuthResult<EncouragementTemplateDto>> CreateTemplateAsync(UpsertTemplateRequest req, CancellationToken ct)
    {
        var text = req.Text.Trim();
        if (text.Length is < 2 or > 120 || text.Any(char.IsControl)) return new AuthFailure(AuthCodes.InvalidInput);
        var entity = new EncouragementTemplate { Category = req.Category, Text = text, IsActive = req.IsActive, SortOrder = req.SortOrder };
        db.EncouragementTemplates.Add(entity);
        await db.SaveChangesAsync(ct);
        return ToDto(entity);
    }

    public async Task<AuthResult<EncouragementTemplateDto>> UpdateTemplateAsync(int id, UpsertTemplateRequest req, CancellationToken ct)
    {
        var entity = await db.EncouragementTemplates.FirstOrDefaultAsync(t => t.Id == id, ct);
        if (entity is null) return new AuthFailure(AuthCodes.TemplateNotFound);
        var text = req.Text.Trim();
        if (text.Length is < 2 or > 120 || text.Any(char.IsControl)) return new AuthFailure(AuthCodes.InvalidInput);
        entity.Category = req.Category;
        entity.Text = text;
        entity.IsActive = req.IsActive;
        entity.SortOrder = req.SortOrder;
        await db.SaveChangesAsync(ct);
        return ToDto(entity);
    }

    public async Task<AuthFailure?> DisableTemplateAsync(int id, CancellationToken ct)
    {
        var entity = await db.EncouragementTemplates.FirstOrDefaultAsync(t => t.Id == id, ct);
        if (entity is null) return new AuthFailure(AuthCodes.TemplateNotFound);
        entity.IsActive = false;
        await db.SaveChangesAsync(ct);
        return null;
    }

    public async Task<AuthFailure?> SendToMemberAsync(Guid senderId, Guid groupId, SendEncouragementRequest req, CancellationToken ct)
    {
        var today = EgyptTime.Today(time);
        var current = await calendar.CurrentAsync(ct);
        if (!tokens.TryUnprotect(req.RecipientToken, groupId, current.Year, current.Month, out var recipientId))
            return new AuthFailure(AuthCodes.InvalidRecipientToken);
        if (recipientId == senderId) return new AuthFailure(AuthCodes.InvalidRecipientToken);

        var groupActive = await db.Groups.AsNoTracking().AnyAsync(g => g.Id == groupId && g.IsActive, ct);
        if (!groupActive) return new AuthFailure(AuthCodes.GroupNotFound);

        var members = await db.GroupMembers.AsNoTracking()
            .Where(m => m.GroupId == groupId && (m.UserId == senderId || m.UserId == recipientId))
            .Select(m => m.UserId)
            .ToListAsync(ct);
        if (members.Count < 2) return new AuthFailure(AuthCodes.OutOfScope);

        var template = await db.EncouragementTemplates.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == req.TemplateId && t.IsActive, ct);
        if (template is null) return new AuthFailure(AuthCodes.TemplateNotFound);

        var allowed = await db.Users.AsNoTracking()
            .Where(u => u.Id == recipientId)
            .Select(u => (bool?)u.AllowEncouragement)
            .FirstOrDefaultAsync(ct);
        if (allowed != true) return new AuthFailure(AuthCodes.EncouragementDisabled);

        if (await db.EncouragementLogs.AnyAsync(l => l.SenderId == senderId && l.RecipientId == recipientId && l.CairoDate == today, ct))
            return new AuthFailure(AuthCodes.EncouragementPairLimit);

        var sentToday = await db.EncouragementLogs.CountAsync(l => l.SenderId == senderId && l.CairoDate == today, ct);
        if (sentToday >= MaxPerSenderPerDay) return new AuthFailure(AuthCodes.EncouragementDailyLimit);

        var now = time.GetUtcNow();
        db.EncouragementLogs.Add(new EncouragementLog
        {
            SenderId = senderId,
            RecipientId = recipientId,
            GroupId = groupId,
            TemplateId = template.Id,
            CairoDate = today,
            CreatedAt = now,
        });
        db.Messages.Add(new Message
        {
            ToUserId = recipientId,
            GroupId = groupId,
            Kind = MessageKind.Encouragement,
            Title = null,
            Body = AnonymousPrefix + template.Text,
            CreatedAt = now,
            CreatedById = null,
            IsSystemMessage = false,
        });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return new AuthFailure(AuthCodes.EncouragementPairLimit);
        }

        pushes.Enqueue(new MessagePushJob([recipientId]));
        return null;
    }

    public async Task<AuthResult<EncourageInactiveResponse>> EncourageInactiveAsync(
        AdminScope scope,
        Guid groupId,
        EncourageInactiveRequest req,
        CancellationToken ct)
    {
        if (!scope.IsSuperAdmin && !scope.GroupIds.Contains(groupId))
            return new AuthFailure(AuthCodes.OutOfScope);

        var groupActive = await db.Groups.AsNoTracking().AnyAsync(g => g.Id == groupId && g.IsActive, ct);
        if (!groupActive) return new AuthFailure(AuthCodes.OutOfScope);

        var today = EgyptTime.Today(time);
        if (await db.GroupInactiveEncourageLogs.AnyAsync(b => b.GroupId == groupId && b.CairoDate == today, ct))
            return new AuthFailure(AuthCodes.InactiveEncourageDailyLimit);

        var template = await db.EncouragementTemplates.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == req.TemplateId && t.IsActive, ct);
        if (template is null) return new AuthFailure(AuthCodes.TemplateNotFound);

        var memberIds = await db.GroupMembers.AsNoTracking()
            .Where(m => m.GroupId == groupId)
            .Select(m => new { m.UserId, m.JoinedOn })
            .ToListAsync(ct);
        var ids = memberIds.Select(m => m.UserId).ToList();

        var lastDates = (await db.DailyLogs.AsNoTracking()
            .Where(l => ids.Contains(l.UserId))
            .GroupBy(l => l.UserId)
            .Select(g => new { g.Key, Last = g.Max(l => l.Date) })
            .ToListAsync(ct)).ToDictionary(x => x.Key, x => x.Last);

        var allowedMap = await db.Users.AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .Select(u => new { u.Id, u.AllowEncouragement })
            .ToDictionaryAsync(u => u.Id, u => u.AllowEncouragement, ct);

        var recipients = new List<Guid>();
        foreach (var m in memberIds)
        {
            if (m.UserId == scope.UserId) continue;
            if (today.DayNumber - m.JoinedOn.DayNumber < req.Days) continue;
            if (lastDates.TryGetValue(m.UserId, out var last) && today.DayNumber - last.DayNumber < req.Days) continue;
            if (!allowedMap.GetValueOrDefault(m.UserId)) continue;
            recipients.Add(m.UserId);
        }

        var now = time.GetUtcNow();
        db.GroupInactiveEncourageLogs.Add(new GroupInactiveEncourageLog
        {
            GroupId = groupId,
            CairoDate = today,
            TemplateId = template.Id,
            SentCount = recipients.Count,
            TriggeredById = scope.UserId,
            CreatedAt = now,
        });

        foreach (var rid in recipients)
        {
            db.Messages.Add(new Message
            {
                ToUserId = rid,
                GroupId = groupId,
                Kind = MessageKind.Encouragement,
                Title = null,
                Body = AnonymousPrefix + template.Text,
                CreatedAt = now,
                CreatedById = null,
                IsSystemMessage = false,
            });
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return new AuthFailure(AuthCodes.InactiveEncourageDailyLimit);
        }

        if (recipients.Count > 0) pushes.Enqueue(new MessagePushJob(recipients));
        log.LogInformation("Audit: {Actor} encouraged {Count} inactive members in group {Group}", scope.UserId, recipients.Count, groupId);
        return new EncourageInactiveResponse { Sent = recipients.Count };
    }

    private static EncouragementTemplateDto ToDto(EncouragementTemplate t) =>
        new() { Id = t.Id, Category = t.Category, Text = t.Text, IsActive = t.IsActive, SortOrder = t.SortOrder };
}
