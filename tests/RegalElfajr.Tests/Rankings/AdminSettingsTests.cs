using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using RegalElfajr.Api.Features.Admin;
using RegalElfajr.Api.Features.Rankings;

namespace RegalElfajr.Tests.Rankings;

public class AdminSettingsTests
{
    [Fact]
    public async Task Put_hijri_offset_updates_today_validates_range_and_shifts_live_board_when_prev_not_final()
    {
        var clock = new FakeTimeProvider(RankingFixture.DefaultNowUtc);
        using var fx = await RankingFixture.CreateAsync(clock);

        // Out of range -> 400
        Assert.Equal(HttpStatusCode.BadRequest, (await fx.S.PutAsJsonAsync("/api/admin/settings/hijri-offset", new { offset = 2 })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await fx.S.PutAsJsonAsync("/api/admin/settings/hijri-offset", new { offset = -2 })).StatusCode);

        // Before offset change: Sha'ban 1448 starts 2027-01-09; 2027-01-20 = 12 Sha'ban 1448.
        var beforeBoard = await fx.U1Client.GetFromJsonAsync<LeaderboardDto>("/api/leaderboard");
        Assert.Equal(RankingFixture.ShabanFrom, beforeBoard!.Month.From);

        // Set offset +1 -> today shifts to 13 Sha'ban 1448, live Sha'ban starts 2027-01-08 (since Rajab isn't final yet).
        var put = await fx.S.PutAsJsonAsync("/api/admin/settings/hijri-offset", new { offset = 1 });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var resp = await put.Content.ReadFromJsonAsync<HijriOffsetResponse>();
        Assert.Equal(1, resp!.HijriOffset);
        Assert.Equal(1448, resp.Today.Year);
        Assert.Equal(8, resp.Today.Month);
        Assert.Equal(13, resp.Today.Day);

        var shiftedBoard = await fx.U1Client.GetFromJsonAsync<LeaderboardDto>("/api/leaderboard");
        Assert.Equal(new DateOnly(2027, 1, 8), shiftedBoard!.Month.From);

        // Reset offset to 0, finalize Rajab (ToDate = 2027-01-08), then set offset to +1 again:
        // Sha'ban now clamps at Rajab.ToDate + 1 = 2027-01-09 (Decision 4: no overlap!).
        await fx.S.PutAsJsonAsync("/api/admin/settings/hijri-offset", new { offset = 0 });
        Assert.True(await fx.F.Services.GetRequiredService<IRankingFinalizer>().EnsureFinalizedAsync(1448, 7));

        await fx.S.PutAsJsonAsync("/api/admin/settings/hijri-offset", new { offset = 1 });
        var clampedBoard = await fx.U1Client.GetFromJsonAsync<LeaderboardDto>("/api/leaderboard");
        Assert.Equal(new DateOnly(2027, 1, 9), clampedBoard!.Month.From);
    }
}
