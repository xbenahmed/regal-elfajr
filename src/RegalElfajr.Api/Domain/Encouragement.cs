namespace RegalElfajr.Api.Domain;

/// <summary>Seeded or SuperAdmin-managed fixed encouragement phrase. Non-SuperAdmins may only send active templates.</summary>
public class EncouragementTemplate
{
    public int Id { get; set; }

    /// <summary>Category label: encourage, after_prayer, inactive, general.</summary>
    public string Category { get; set; } = "encourage";

    /// <summary>Exact Arabic phrase text (1–120 chars).</summary>
    public string Text { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public int SortOrder { get; set; }
}

/// <summary>Tracks anonymous member-to-member encouragement phrases for daily limits (10/day sender, 1/day pair).</summary>
public class EncouragementLog
{
    public long Id { get; set; }

    public Guid SenderId { get; set; }

    public Guid RecipientId { get; set; }

    public Guid GroupId { get; set; }

    public int TemplateId { get; set; }

    public DateOnly CairoDate { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Enforces at most one «شجّع المتغيبين» batch per group per Cairo day.</summary>
public class GroupInactiveEncourageLog
{
    public long Id { get; set; }

    public Guid GroupId { get; set; }

    public DateOnly CairoDate { get; set; }

    public int TemplateId { get; set; }

    public int SentCount { get; set; }

    public Guid? TriggeredById { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>User-submitted report on an inappropriate group name/content (SuperAdmin reviews and disables).</summary>
public class GroupReport
{
    public long Id { get; set; }

    public Guid GroupId { get; set; }

    public Guid ReporterUserId { get; set; }

    /// <summary>Reason code: inappropriate_name, spam, other.</summary>
    public string Reason { get; set; } = "inappropriate_name";

    public string? Note { get; set; }

    public DateOnly CairoDate { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? ResolvedAt { get; set; }

    public Guid? ResolvedById { get; set; }
}
