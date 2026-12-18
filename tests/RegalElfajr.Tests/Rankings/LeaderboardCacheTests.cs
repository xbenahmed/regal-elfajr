using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Time.Testing;
using RegalElfajr.Api.Features.Rankings;

namespace RegalElfajr.Tests.Rankings;

public sealed class LeaderboardCacheTests : IDisposable
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 15, 0, 0, 0, TimeSpan.Zero));
    private readonly MemoryCache _memory = new(new MemoryCacheOptions());
    private readonly LeaderboardCache _cache;

    public LeaderboardCacheTests() => _cache = new LeaderboardCache(_memory, _time);

    public void Dispose() => _memory.Dispose();

    [Fact]
    public async Task Twenty_concurrent_callers_run_the_factory_once()
    {
        var runs = 0;
        async Task<int> Factory(CancellationToken ct)
        {
            Interlocked.Increment(ref runs);
            await Task.Delay(100, ct);
            return 42;
        }

        var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Task.Run(() => _cache.GetOrCreateAsync("k", Factory, default))));
        Assert.All(results, r => Assert.Equal(42, r));
        Assert.Equal(1, runs);
    }

    [Fact]
    public async Task The_value_is_recomputed_after_the_ttl()
    {
        var runs = 0;
        Task<int> Factory(CancellationToken _) => Task.FromResult(++runs);

        Assert.Equal(1, await _cache.GetOrCreateAsync("k", Factory, default));
        _time.Advance(LeaderboardCache.Ttl - TimeSpan.FromSeconds(1));
        Assert.Equal(1, await _cache.GetOrCreateAsync("k", Factory, default));
        _time.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(2, await _cache.GetOrCreateAsync("k", Factory, default));
    }

    [Fact]
    public async Task A_failing_factory_is_not_cached()
    {
        var runs = 0;
        Task<int> Factory(CancellationToken _) => ++runs == 1 ? throw new InvalidOperationException("boom") : Task.FromResult(7);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _cache.GetOrCreateAsync("k", Factory, default));
        Assert.Equal(7, await _cache.GetOrCreateAsync("k", Factory, default));
        Assert.Equal(2, runs);
    }

    [Fact]
    public async Task Invalidate_forces_a_recompute()
    {
        var runs = 0;
        Task<int> Factory(CancellationToken _) => Task.FromResult(++runs);

        await _cache.GetOrCreateAsync("k", Factory, default);
        _cache.Invalidate("k");
        Assert.Equal(2, await _cache.GetOrCreateAsync("k", Factory, default));
    }

    [Fact]
    public void Keys_do_not_collide()
    {
        var group = Guid.Parse("11111111-2222-3333-4444-555555555555");
        Assert.Equal("board:global:1448-06", LeaderboardCache.GlobalKey(1448, 6));
        Assert.Equal("board:group:11111111222233334444555555555555:1448-06", LeaderboardCache.GroupKey(group, 1448, 6));
        Assert.NotEqual(LeaderboardCache.GlobalKey(1448, 6), LeaderboardCache.GlobalKey(1448, 7));
        Assert.NotEqual(LeaderboardCache.GroupKey(group, 1448, 6), LeaderboardCache.GroupKey(Guid.NewGuid(), 1448, 6));
    }
}
