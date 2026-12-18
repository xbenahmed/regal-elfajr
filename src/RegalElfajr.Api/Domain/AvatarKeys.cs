namespace RegalElfajr.Api.Domain;

/// <summary>The preset avatars (av1…av5, matching --av1…--av5 on the client). Uploads are a later feature.</summary>
public static class AvatarKeys
{
    public static readonly IReadOnlyList<string> All = ["av1", "av2", "av3", "av4", "av5"];

    public static bool IsValid(string? key) => key is not null && All.Contains(key);
}
