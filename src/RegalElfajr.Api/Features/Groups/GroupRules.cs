using RegalElfajr.Api.Domain;

namespace RegalElfajr.Api.Features.Groups;

/// <summary>Shared group input cleanup and validation used by both SuperAdmin and self-serve group creation.</summary>
public static class GroupRules
{
    public static string? CleanName(string? raw)
    {
        var trimmed = raw?.Trim();
        if (trimmed is null || trimmed.Length is < 2 or > 60) return null;
        return trimmed.Any(char.IsControl) ? null : trimmed;
    }

    public static (bool Ok, string? Value) CleanPlace(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return (true, null);
        var trimmed = raw.Trim();
        if (trimmed.Length > 80 || trimmed.Any(char.IsControl)) return (false, null);
        return (true, trimmed);
    }

    public static GroupKind ParseKind(string kind) => Enum.Parse<GroupKind>(kind, ignoreCase: true);
}
