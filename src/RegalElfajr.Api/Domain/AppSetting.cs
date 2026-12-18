namespace RegalElfajr.Api.Domain;

/// <summary>Well-known keys stored in <see cref="AppSetting"/>.</summary>
public static class AppSettingKeys
{
    public const string HijriOffset = "HijriOffset";
}

/// <summary>App-wide key/value setting editable by the super admin.</summary>
public class AppSetting
{
    public string Key { get; set; } = string.Empty;

    public string Value { get; set; } = string.Empty;

    public DateTimeOffset UpdatedAt { get; set; }
}
