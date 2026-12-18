using System.Text.Json;

namespace RegalElfajr.Api.Domain.Prayer;

/// <summary>A governorate capital used as the coordinates for prayer times.</summary>
public sealed record Governorate(string Id, string Name, double Lat, double Lng);

/// <summary>
/// The 27 governorates, loaded once from <c>src/shared/governorates.json</c> (embedded) so the API and the
/// Angular app share one source.
/// </summary>
public static class Governorates
{
    private static readonly Lazy<IReadOnlyList<Governorate>> Loaded = new(Load);
    private static readonly Lazy<Dictionary<string, Governorate>> ById =
        new(() => Loaded.Value.ToDictionary(g => g.Id, StringComparer.Ordinal));

    /// <summary>All governorates in file order.</summary>
    public static IReadOnlyList<Governorate> All => Loaded.Value;

    /// <summary>The governorate with this id, or null.</summary>
    public static Governorate? Find(string? id) =>
        id is not null && ById.Value.TryGetValue(id, out var g) ? g : null;

    private static IReadOnlyList<Governorate> Load()
    {
        using var stream = typeof(Governorates).Assembly.GetManifestResourceStream("RegalElfajr.governorates.json")
            ?? throw new InvalidOperationException("Embedded resource RegalElfajr.governorates.json is missing.");
        var list = JsonSerializer.Deserialize<List<Governorate>>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web))
            ?? throw new InvalidOperationException("governorates.json is empty.");
        return list;
    }
}
