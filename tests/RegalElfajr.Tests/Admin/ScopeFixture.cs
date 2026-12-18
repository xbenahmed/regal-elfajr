using RegalElfajr.Tests.Support;
using static RegalElfajr.Tests.Support.GroupTestHelpers;

namespace RegalElfajr.Tests.Admin;

/// <summary>
/// Groups A and B (active) and C (inactive). Admin <c>a</c> → A and C; admin <c>b</c> → B. Members: u1 ∈ A (10 days),
/// u2 ∈ B, u3 ∈ A (joined today) and B (20 days ago), u4 in no group. Super admin <c>s</c>. Logs on days −15, −5 and today.
/// </summary>
public sealed class ScopeFixture : IDisposable
{
    public ApiFactory F { get; } = new(probes: false);
    public HttpClient A = null!, B = null!, S = null!, Plain = null!, Anonymous = null!;
    public Guid AId, BId, U1, U2, U3, U4, SId, PlainId, GroupA, GroupB, GroupC;

    public static async Task<ScopeFixture> CreateAsync(Dictionary<string, string?>? config = null)
    {
        var fx = new ScopeFixture();
        await fx.InitAsync();
        return fx;
    }

    private async Task InitAsync()
    {
        F.EnsureDatabase();
        (A, AId) = await F.SignedInAsync("a@x.com");
        (B, BId) = await F.SignedInAsync("b@x.com");
        (_, U1) = await F.SignedInAsync("u1@x.com");
        (_, U2) = await F.SignedInAsync("u2@x.com");
        (_, U3) = await F.SignedInAsync("u3@x.com");
        (_, U4) = await F.SignedInAsync("u4@x.com");
        (S, SId) = await F.SignedInAsync("s@x.com");
        (Plain, PlainId) = await F.SignedInAsync("plain@x.com");
        Anonymous = F.CreateApiClient();

        GroupA = (await CreateGroupAsync(F, "A", "TST-AAAAA")).Id;
        GroupB = (await CreateGroupAsync(F, "B", "TST-BBBBB")).Id;
        GroupC = (await CreateGroupAsync(F, "C", "TST-CCCCC", active: false)).Id;
        await MakeAdminAsync(F, AId, GroupA, GroupC);
        await MakeAdminAsync(F, BId, GroupB);
        await MakeSuperAdminAsync(F, SId);

        var today = Today();
        await AddMemberAsync(F, GroupA, U1, today.AddDays(-10));
        await AddMemberAsync(F, GroupB, U2, today.AddDays(-10));
        await AddMemberAsync(F, GroupA, U3, today);
        await AddMemberAsync(F, GroupB, U3, today.AddDays(-20));
        foreach (var u in new[] { U1, U2, U3, U4 })
            await SeedLogsAsync(F, u, (today.AddDays(-15), "fajr", 2), (today.AddDays(-5), "fajr", 2), (today, "fajr", 1));
    }

    public void Dispose() => F.Dispose();
}
