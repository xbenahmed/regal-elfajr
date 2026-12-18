namespace RegalElfajr.Api.Features.Logs;

public sealed class SyncOptions
{
    public const string Section = "Sync";

    /// <summary>Rows returned per sync call; more waiting means <c>hasMore</c>.</summary>
    public int PageSize { get; set; } = 1000;
}
