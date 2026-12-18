using Microsoft.Extensions.Time.Testing;
using RegalElfajr.Api.Domain;
using RegalElfajr.Tests.Support;
using static RegalElfajr.Tests.Support.GroupTestHelpers;
using static RegalElfajr.Tests.Support.RankingTestHelpers;

namespace RegalElfajr.Tests.Rankings;

/// <summary>
/// Shared ranking test fixture pinned at 2027-01-20 12:00 Cairo (12 Sha'ban 1448 AH):
/// Groups A, B (active) and C (inactive); admins a -> A/C, b -> B, super admin s, plain user.
/// u1..u6 have Sha'ban (1448/8) and Rajab (1448/7) logs including a cross-month streak run.
/// </summary>
public sealed class RankingFixture : IDisposable
{
    // 2027-01-20 12:00 Cairo (UTC+2 in Jan) = 10:00Z. Sha'ban 1448 starts 2027-01-09.
    public static readonly DateTimeOffset DefaultNowUtc = new(2027, 1, 20, 10, 0, 0, TimeSpan.Zero);
    public static readonly DateOnly DefaultToday = new(2027, 1, 20);
    public static readonly DateOnly RajabFrom = new(2026, 12, 10);
    public static readonly DateOnly ShabanFrom = new(2027, 1, 9);

    public FakeTimeProvider Clock { get; }
    public ApiFactory F { get; }
    public HttpClient A = null!, B = null!, S = null!, Plain = null!, Anonymous = null!;
    public HttpClient U1Client = null!, U2Client = null!, U3Client = null!, U4Client = null!, U5Client = null!, U6Client = null!;
    public Guid AId, BId, SId, PlainId, U1, U2, U3, U4, U5, U6;
    public Guid GroupA, GroupB, GroupC;

    private RankingFixture(FakeTimeProvider clock, Dictionary<string, string?>? config)
    {
        Clock = clock;
        F = new ApiFactory(probes: false, config: config, time: clock);
    }

    public static async Task<RankingFixture> CreateAsync(
        FakeTimeProvider? clock = null,
        Dictionary<string, string?>? config = null)
    {
        var fx = new RankingFixture(clock ?? new FakeTimeProvider(DefaultNowUtc), config);
        await fx.InitAsync();
        return fx;
    }

    private async Task InitAsync()
    {
        F.EnsureDatabase();
        (A, AId) = await F.SignedInAsync("rank-a@x.com");
        (B, BId) = await F.SignedInAsync("rank-b@x.com");
        (S, SId) = await F.SignedInAsync("rank-s@x.com");
        (Plain, PlainId) = await F.SignedInAsync("rank-plain@x.com");
        (U1Client, U1) = await F.SignedInAsync("rank-u1@x.com");
        (U2Client, U2) = await F.SignedInAsync("rank-u2@x.com");
        (U3Client, U3) = await F.SignedInAsync("rank-u3@x.com");
        (U4Client, U4) = await F.SignedInAsync("rank-u4@x.com");
        (U5Client, U5) = await F.SignedInAsync("rank-u5@x.com");
        (U6Client, U6) = await F.SignedInAsync("rank-u6@x.com");
        Anonymous = F.CreateApiClient();

        await SetDisplayNameAsync(F, U1, "أبو بكر");
        await SetDisplayNameAsync(F, U2, "عمر");
        await SetDisplayNameAsync(F, U3, "عثمان");
        await SetDisplayNameAsync(F, U4, "علي");
        await SetDisplayNameAsync(F, U5, "حمزة");
        await SetDisplayNameAsync(F, U6, "طارق");
        await SetHiddenAsync(F, U5, true);

        GroupA = (await CreateGroupAsync(F, "مسجد النور", "RNK-AAAAA")).Id;
        GroupB = (await CreateGroupAsync(F, "مسجد الهدى", "RNK-BBBBB")).Id;
        GroupC = (await CreateGroupAsync(F, "مجموعة متوقفة", "RNK-CCCCC", active: false)).Id;
        await MakeAdminAsync(F, AId, GroupA, GroupC);
        await MakeAdminAsync(F, BId, GroupB);
        await MakeSuperAdminAsync(F, SId);

        var beforeMonth = RajabFrom.AddDays(-5);
        await AddMemberAsync(F, GroupA, U1, beforeMonth);
        await AddMemberAsync(F, GroupB, U2, beforeMonth);
        await AddMemberAsync(F, GroupA, U3, DefaultToday); // joined today in A
        await AddMemberAsync(F, GroupB, U3, beforeMonth);  // joined before month in B
        // u4 in no group
        await AddMemberAsync(F, GroupA, U5, beforeMonth);
        await AddMemberAsync(F, GroupA, U6, beforeMonth);

        // u1 & u5: 5 days end of Rajab (days 26..30) + 5 days start of Sha'ban (days 1..5) = 10-day run.
        // Day 2 of Sha'ban (2027-01-10) is the 7th consecutive day -> +10 bonus (Sha'ban = 60 pts for u1).
        // u5 adds dhuhr=2 on Sha'ban day 1 and Rajab day 30 -> 63 pts in Sha'ban, 53 pts in Rajab (beats u1 on points).
        for (var d = 26; d <= 30; d++)
        {
            await SeedMonthAsync(F, U1, RajabFrom, (d, HabitKeys.Fajr, 2));
            await SeedMonthAsync(F, U5, RajabFrom, (d, HabitKeys.Fajr, 2));
        }
        await SeedMonthAsync(F, U5, RajabFrom, (30, "dhuhr", 2));

        for (var d = 1; d <= 5; d++)
        {
            await SeedMonthAsync(F, U1, ShabanFrom, (d, HabitKeys.Fajr, 2));
            await SeedMonthAsync(F, U5, ShabanFrom, (d, HabitKeys.Fajr, 2));
        }
        await SeedMonthAsync(F, U5, ShabanFrom, (1, "dhuhr", 2));

        // u3: Rajab days 1..3 (3 days), Sha'ban days 9..12 (4 days; day 12 is 2027-01-20 so only 1 day in A).
        await SeedMonthAsync(F, U3, RajabFrom, (1, HabitKeys.Fajr, 2), (2, HabitKeys.Fajr, 2), (3, HabitKeys.Fajr, 2));
        for (var d = 9; d <= 12; d++)
        {
            await SeedMonthAsync(F, U3, ShabanFrom, (d, HabitKeys.Fajr, 2));
        }

        // u2: Rajab days 1..2 (2 days), Sha'ban days 1..3 (3 days).
        await SeedMonthAsync(F, U2, RajabFrom, (1, HabitKeys.Fajr, 2), (2, HabitKeys.Fajr, 2));
        await SeedMonthAsync(F, U2, ShabanFrom, (1, HabitKeys.Fajr, 2), (2, HabitKeys.Fajr, 2), (3, HabitKeys.Fajr, 2));

        // u4: Rajab day 1 (1 day), Sha'ban days 1..2 (2 days).
        await SeedMonthAsync(F, U4, RajabFrom, (1, HabitKeys.Fajr, 2));
        await SeedMonthAsync(F, U4, ShabanFrom, (1, HabitKeys.Fajr, 2), (2, HabitKeys.Fajr, 2));

        // u6: home Fajr + other habits (0 mosque days -> never ranked).
        await SeedMonthAsync(F, U6, ShabanFrom,
            (1, HabitKeys.Fajr, 1), (1, "dhuhr", 2), (1, HabitKeys.Quran, 5),
            (2, HabitKeys.Fajr, 1), (2, "azkar_am", 1));
    }

    public void Dispose() => F.Dispose();
}
