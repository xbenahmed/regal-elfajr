using System.ComponentModel.DataAnnotations;

namespace RegalElfajr.Api.Features.Messages;

public sealed class EncouragementTemplateDto
{
    public int Id { get; init; }
    public string Category { get; init; } = string.Empty;
    public string Text { get; init; } = string.Empty;
    public bool IsActive { get; init; }
    public int SortOrder { get; init; }
}

public sealed class UpsertTemplateRequest
{
    [Required]
    [StringLength(24)]
    [RegularExpression("^(encourage|after_prayer|inactive|general)$")]
    public string Category { get; init; } = "encourage";

    [Required]
    [StringLength(120, MinimumLength = 2)]
    public string Text { get; init; } = string.Empty;

    public bool IsActive { get; init; } = true;

    [Range(0, 1000)]
    public int SortOrder { get; init; }
}

/// <summary>Member-to-member anonymous encouragement request. Accepts an opaque token and templateId only (no free text).</summary>
public sealed class SendEncouragementRequest
{
    [Required]
    [StringLength(512, MinimumLength = 1)]
    public string RecipientToken { get; init; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int TemplateId { get; init; }
}

/// <summary>Group-admin batch encouragement for inactive members. Accepts templateId only (no free text).</summary>
public sealed class EncourageInactiveRequest
{
    [Range(1, int.MaxValue)]
    public int TemplateId { get; init; }

    [Range(2, 30)]
    public int Days { get; init; } = 3;
}

public sealed class EncourageInactiveResponse
{
    public int Sent { get; init; }
}

public sealed class ReportGroupRequest
{
    [Required]
    [StringLength(32)]
    [RegularExpression("^(inappropriate_name|spam|other)$")]
    public string Reason { get; init; } = "inappropriate_name";

    [StringLength(200)]
    public string? Note { get; init; }
}

public sealed class ReportGroupByCodeRequest
{
    [Required]
    [StringLength(16)]
    public string Code { get; init; } = string.Empty;

    [Required]
    [StringLength(32)]
    [RegularExpression("^(inappropriate_name|spam|other)$")]
    public string Reason { get; init; } = "inappropriate_name";

    [StringLength(200)]
    public string? Note { get; init; }
}

public sealed class GroupReportDto
{
    public long Id { get; init; }
    public Guid GroupId { get; init; }
    public string GroupName { get; init; } = string.Empty;
    public bool GroupIsActive { get; init; }
    public string ReporterName { get; init; } = string.Empty;
    public string Reason { get; init; } = string.Empty;
    public string? Note { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? ResolvedAt { get; init; }
}
