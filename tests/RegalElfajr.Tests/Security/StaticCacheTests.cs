using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using RegalElfajr.Api.Features.Security;
using RegalElfajr.Tests.Support;

namespace RegalElfajr.Tests.Security;

public class StaticCacheTests
{
    [Theory]
    [InlineData("index.html", StaticCacheSetup.NoCache)]
    [InlineData("ngsw-worker.js", StaticCacheSetup.NoCache)]
    [InlineData("ngsw.json", StaticCacheSetup.NoCache)]
    [InlineData("safety-worker.js", StaticCacheSetup.NoCache)]
    [InlineData("worker-basic.min.js", StaticCacheSetup.NoCache)]
    [InlineData("manifest.webmanifest", StaticCacheSetup.NoCache)]
    [InlineData("theme-init.js", StaticCacheSetup.NoCache)]
    [InlineData("main-QQNDHEBY.js", StaticCacheSetup.LongImmutable)]
    [InlineData("chunk-0XtIPfy-.js", StaticCacheSetup.LongImmutable)]
    [InlineData("styles-TI67OQF7.css", StaticCacheSetup.LongImmutable)]
    [InlineData("amiri-arabic-400-normal-ETUA542I.woff2", StaticCacheSetup.LongImmutable)]
    [InlineData("icon-192.png", StaticCacheSetup.ShortPublic)]
    public void CacheControlFor_assigns_expected_policy(string fileName, string expected)
    {
        Assert.Equal(expected, StaticCacheSetup.CacheControlFor(fileName));
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/start")]
    [InlineData("/ngsw.json")]
    [InlineData("/ngsw-worker.js")]
    [InlineData("/safety-worker.js")]
    [InlineData("/manifest.webmanifest")]
    public async Task Entry_and_service_worker_files_return_no_cache(string path)
    {
        using var factory = new ApiFactory(useSqlite: false);
        using var client = factory.CreateClient();
        var response = await client.GetAsync(path);
        response.EnsureSuccessStatusCode();
        Assert.Equal(StaticCacheSetup.NoCache, response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task Hashed_bundle_returns_long_immutable_cache()
    {
        using var factory = new ApiFactory(useSqlite: false);
        using var client = factory.CreateClient();
        var webRoot = factory.Services.GetRequiredService<IWebHostEnvironment>().WebRootPath;
        var mainFile = Path.GetFileName(Directory.GetFiles(webRoot, "main-*.js").Single());

        var response = await client.GetAsync($"/{mainFile}");
        response.EnsureSuccessStatusCode();
        var cacheControl = response.Headers.CacheControl;
        Assert.NotNull(cacheControl);
        Assert.True(cacheControl.Public);
        Assert.Equal(TimeSpan.FromDays(365), cacheControl.MaxAge);
        Assert.Contains("immutable", response.Headers.GetValues("Cache-Control").Single());
    }
}
