using System.Text.RegularExpressions;
using Microsoft.AspNetCore.StaticFiles;

namespace RegalElfajr.Api.Features.Security;

/// <summary>
/// Cache headers for the SPA and its service worker. Entry files (index.html, ngsw*, manifest) are never cached
/// blindly so a new deploy never collides with an old service worker; content-hashed bundles cache for a year.
/// </summary>
public static partial class StaticCacheSetup
{
    public const string NoCache = "no-cache";
    public const string LongImmutable = "public, max-age=31536000, immutable";
    public const string ShortPublic = "public, max-age=3600";

    private static readonly HashSet<string> NoCacheFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        "index.html",
        "ngsw-worker.js",
        "ngsw.json",
        "safety-worker.js",
        "worker-basic.min.js",
        "manifest.webmanifest",
        "theme-init.js",
    };

    [GeneratedRegex(@"-[A-Za-z0-9_-]{8}\.(?:js|css|woff2?|ttf|otf|svg|png)$")]
    private static partial Regex HashedAssetRegex();

    public static StaticFileOptions FileOptions { get; } = new()
    {
        OnPrepareResponse = ctx =>
        {
            ctx.Context.Response.Headers.CacheControl = CacheControlFor(ctx.File.Name);
        },
    };

    /// <summary>Returns the Cache-Control header value for a served static file name.</summary>
    public static string CacheControlFor(string fileName)
    {
        if (NoCacheFiles.Contains(fileName))
        {
            return NoCache;
        }
        return HashedAssetRegex().IsMatch(fileName) ? LongImmutable : ShortPublic;
    }
}
