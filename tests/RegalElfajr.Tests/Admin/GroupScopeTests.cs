using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Admin;
using RegalElfajr.Tests.Support;
using static RegalElfajr.Tests.Support.GroupTestHelpers;

namespace RegalElfajr.Tests.Admin;

/// <summary>Enforces server-side group scoping: what an admin can see is decided on the server, from the database.</summary>
public sealed class GroupScopeTests : IDisposable
{
    private readonly ApiFactory _f = new(probes: false);
    private Guid _a, _b, _u1, _u2, _u3, _u4, _s, _plain, _gA, _gB, _gC;

    public GroupScopeTests() => _f.EnsureDatabase();

    public void Dispose() => _f.Dispose();

    private async Task SeedAsync()
    {
        Guid Id((HttpClient, Guid) x) => x.Item2;
        _a = Id(await _f.SignedInAsync("a@x.com")); _b = Id(await _f.SignedInAsync("b@x.com"));
        _u1 = Id(await _f.SignedInAsync("u1@x.com")); _u2 = Id(await _f.SignedInAsync("u2@x.com"));
        _u3 = Id(await _f.SignedInAsync("u3@x.com")); _u4 = Id(await _f.SignedInAsync("u4@x.com"));
        _s = Id(await _f.SignedInAsync("s@x.com")); _plain = Id(await _f.SignedInAsync("plain@x.com"));
        _gA = (await CreateGroupAsync(_f, "A", "TST-AAAAA")).Id;
        _gB = (await CreateGroupAsync(_f, "B", "TST-BBBBB")).Id;
        _gC = (await CreateGroupAsync(_f, "C", "TST-CCCCC", active: false)).Id;
        await MakeAdminAsync(_f, _a, _gA, _gC);
        await MakeAdminAsync(_f, _b, _gB);
        await MakeSuperAdminAsync(_f, _s);
        var today = Today();
        await AddMemberAsync(_f, _gA, _u1, today.AddDays(-10));
        await AddMemberAsync(_f, _gB, _u2, today.AddDays(-10));
        await AddMemberAsync(_f, _gA, _u3, today);
        await AddMemberAsync(_f, _gB, _u3, today.AddDays(-20));
        foreach (var u in new[] { _u1, _u2, _u3, _u4 })
            await SeedLogsAsync(_f, u, (today.AddDays(-15), "fajr", 2), (today.AddDays(-5), "fajr", 2), (today, "fajr", 1));
    }

    private async Task<T> WithDb<T>(Func<AppDbContext, IGroupScope, Task<T>> body)
    {
        using var scope = _f.Services.CreateScope();
        return await body(scope.ServiceProvider.GetRequiredService<AppDbContext>(), scope.ServiceProvider.GetRequiredService<IGroupScope>());
    }

    [Fact]
    public async Task A_plain_user_is_not_an_admin_and_rows_without_the_role_do_not_count()
    {
        await SeedAsync();
        Assert.False((await WithDb((_, s) => s.ForUserAsync(_plain))).IsAdmin);

        // GroupAdmin row without the Admin role.
        using (var scope = _f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.GroupAdmins.Add(new RegalElfajr.Api.Domain.GroupAdmin { GroupId = _gA, UserId = _plain });
            await db.SaveChangesAsync();
        }
        Assert.False((await WithDb((_, s) => s.ForUserAsync(_plain))).IsAdmin);
    }

    [Fact]
    public async Task An_admin_has_only_his_active_groups_and_the_super_admin_is_super()
    {
        await SeedAsync();
        var a = await WithDb((_, s) => s.ForUserAsync(_a));
        Assert.Equal([_gA], a.GroupIds); // C is inactive
        Assert.True((await WithDb((_, s) => s.ForUserAsync(_s))).IsSuperAdmin);
    }

    [Fact]
    public async Task Resolve_allows_own_groups_only()
    {
        await SeedAsync();
        var a = await WithDb((_, s) => s.ForUserAsync(_a));
        var s = await WithDb((_, sc) => sc.ForUserAsync(_s));
        Assert.Equal(ScopeKind.All, ScopeQueries.Resolve(a, null).Filter!.Value.Kind);
        Assert.Equal(ScopeKind.Group, ScopeQueries.Resolve(a, _gA.ToString()).Filter!.Value.Kind);
        Assert.Equal("out_of_scope", ScopeQueries.Resolve(a, _gB.ToString()).Error);
        Assert.Equal("out_of_scope", ScopeQueries.Resolve(a, _gC.ToString()).Error);
        Assert.Equal("out_of_scope", ScopeQueries.Resolve(a, "none").Error);
        Assert.Equal("invalid_input", ScopeQueries.Resolve(a, "garbage").Error);
        Assert.Equal(ScopeKind.Ungrouped, ScopeQueries.Resolve(s, "none").Filter!.Value.Kind);
        Assert.Equal(ScopeKind.Group, ScopeQueries.Resolve(s, _gB.ToString()).Filter!.Value.Kind);
    }

    [Fact]
    public async Task An_admin_sees_only_the_members_of_his_groups_with_their_visible_start()
    {
        await SeedAsync();
        var members = await WithDb(async (db, sc) =>
        {
            var scope = await sc.ForUserAsync(_a);
            return await ScopeQueries.VisibleMembers(db, scope, ScopeFilter.All).ToListAsync();
        });
        Assert.Equal(new[] { _u1, _u3 }.Order(), members.Select(m => m.UserId).Order());
        Assert.Equal(Today(), members.Single(m => m.UserId == _u3).VisibleFrom); // joined A today: B's history is not his
        Assert.Equal(Today().AddDays(-10), members.Single(m => m.UserId == _u1).VisibleFrom);
    }

    [Fact]
    public async Task Admin_b_sees_u3_from_his_older_join_date_and_never_u1()
    {
        await SeedAsync();
        var members = await WithDb(async (db, sc) =>
            await ScopeQueries.VisibleMembers(db, await sc.ForUserAsync(_b), ScopeFilter.All).ToListAsync());
        Assert.Equal(new[] { _u2, _u3 }.Order(), members.Select(m => m.UserId).Order());
        Assert.Equal(Today().AddDays(-20), members.Single(m => m.UserId == _u3).VisibleFrom);
    }

    [Fact]
    public async Task Visible_logs_are_clipped_for_admins_and_unclipped_for_the_super_admin()
    {
        await SeedAsync();
        var (adminLogs, superLogs) = await WithDb(async (db, sc) =>
        {
            var a = await ScopeQueries.VisibleLogs(db, await sc.ForUserAsync(_a), ScopeFilter.All).Where(l => l.UserId == _u3).ToListAsync();
            var s = await ScopeQueries.VisibleLogs(db, await sc.ForUserAsync(_s), ScopeFilter.All).Where(l => l.UserId == _u3).ToListAsync();
            return (a, s);
        });
        Assert.Equal([Today()], adminLogs.Select(l => l.Date)); // only the day he joined
        Assert.Equal(3, superLogs.Count);
    }

    [Fact]
    public async Task The_super_admin_sees_everyone_and_none_means_users_in_no_active_group()
    {
        await SeedAsync();
        var (all, ungrouped) = await WithDb(async (db, sc) =>
        {
            var s = await sc.ForUserAsync(_s);
            return (await ScopeQueries.VisibleMembers(db, s, ScopeFilter.All).CountAsync(),
                    await ScopeQueries.VisibleMembers(db, s, new ScopeFilter(ScopeKind.Ungrouped)).Select(m => m.UserId).ToListAsync());
        });
        Assert.Equal(8, all);
        Assert.Contains(_u4, ungrouped);
        Assert.DoesNotContain(_u1, ungrouped);
    }

    [Fact]
    public async Task A_member_who_left_or_belongs_to_another_group_is_not_visible()
    {
        await SeedAsync();
        Assert.Null(await WithDb(async (db, sc) => await ScopeQueries.FindVisibleAsync(db, await sc.ForUserAsync(_a), _u2, default)));
        Assert.Null(await WithDb(async (db, sc) => await ScopeQueries.FindVisibleAsync(db, await sc.ForUserAsync(_a), _u4, default)));
        Assert.NotNull(await WithDb(async (db, sc) => await ScopeQueries.FindVisibleAsync(db, await sc.ForUserAsync(_a), _u1, default)));

        using (var scope = _f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.GroupMembers.Where(m => m.UserId == _u1).ExecuteDeleteAsync();
        }
        Assert.Null(await WithDb(async (db, sc) => await ScopeQueries.FindVisibleAsync(db, await sc.ForUserAsync(_a), _u1, default)));
    }

    [Fact]
    public async Task An_admin_with_zero_managed_groups_sees_nothing()
    {
        await SeedAsync();
        await MakeAdminAsync(_f, _plain); // Admin role, zero GroupAdmin rows

        var (scope, groups, members, logs, found) = await WithDb(async (db, sc) =>
        {
            var s = await sc.ForUserAsync(_plain);
            return (
                s,
                await ScopeQueries.VisibleGroups(db, s).ToListAsync(),
                await ScopeQueries.VisibleMembers(db, s, ScopeFilter.All).ToListAsync(),
                await ScopeQueries.VisibleLogs(db, s, ScopeFilter.All).ToListAsync(),
                await ScopeQueries.FindVisibleAsync(db, s, _u1, default)
            );
        });

        Assert.False(scope.IsSuperAdmin);
        Assert.False(scope.IsAdmin);
        Assert.Empty(scope.GroupIds);
        Assert.Empty(groups);
        Assert.Empty(members);
        Assert.Empty(logs);
        Assert.Null(found);

        var (client, uid) = await _f.SignedInAsync("emptyadmin@x.com");
        await MakeAdminAsync(_f, uid); // zero managed groups
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/admin/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/admin/groups")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/admin/users")).StatusCode);
    }
}
