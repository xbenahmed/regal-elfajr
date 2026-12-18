using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using RegalElfajr.Api.Features.Admin;
using RegalElfajr.Tests.Support;
using static RegalElfajr.Tests.Support.GroupTestHelpers;

namespace RegalElfajr.Tests.Admin;

/// <summary>Guards against a new admin endpoint without a DB-backed policy, against cookie-claim roles, and against privilege escalation.</summary>
public class AdminEndpointPolicyTests
{
    private static readonly Assembly Api = typeof(AdminPolicies).Assembly;

    [Fact]
    public void Every_admin_action_has_a_database_backed_policy_and_is_not_anonymous()
    {
        var controllers = Api.GetTypes().Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract)
            .Where(t => t.GetCustomAttributes<RouteAttribute>().Any(r => r.Template.StartsWith("api/admin", StringComparison.Ordinal)))
            .ToList();
        Assert.NotEmpty(controllers);
        foreach (var c in controllers)
        {
            Assert.Empty(c.GetCustomAttributes<AllowAnonymousAttribute>());
            foreach (var action in c.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                         .Where(m => m.GetCustomAttributes().Any(a => a is HttpMethodAttribute)))
            {
                Assert.Empty(action.GetCustomAttributes<AllowAnonymousAttribute>());
                var policies = c.GetCustomAttributes<AuthorizeAttribute>().Concat(action.GetCustomAttributes<AuthorizeAttribute>())
                    .Select(a => a.Policy).ToList();
                Assert.Contains(policies, p => p is AdminPolicies.AdminArea or AdminPolicies.SuperAdminOnly);
            }
        }
    }

    [Fact]
    public void No_authorize_attribute_uses_roles()
    {
        var offenders = Api.GetTypes()
            .SelectMany(t => t.GetCustomAttributes<AuthorizeAttribute>().Select(a => (t.Name, a))
                .Concat(t.GetMethods().SelectMany(m => m.GetCustomAttributes<AuthorizeAttribute>().Select(a => (t.Name + "." + m.Name, a)))))
            .Where(x => !string.IsNullOrEmpty(x.a.Roles)).Select(x => x.Item1).ToList();
        Assert.Empty(offenders);
    }

    [Fact]
    public void Security_stamp_validation_interval_is_short()
    {
        using var factory = new ApiFactory(useSqlite: false);
        var opts = factory.Services.GetRequiredService<IOptions<SecurityStampValidatorOptions>>().Value;
        Assert.True(opts.ValidationInterval <= TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task Self_serve_admin_is_forbidden_from_superadmin_and_cross_scope_endpoints()
    {
        using var f = new ApiFactory();
        f.EnsureDatabase();
        var (creator, creatorId) = await f.SignedInAsync("selfadmin@x.com");
        var (_, outsiderId) = await f.SignedInAsync("otheruser@x.com");
        var otherGroup = await CreateGroupAsync(f, "مجموعة أخرى", "OTH-CCCC0");

        var created = await creator.PostAsJsonAsync("/api/groups", new { name = "مجموعتي", kind = "friends" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var ownGroupId = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();

        // Hijri offset / settings (SuperAdminOnly)
        Assert.Equal(HttpStatusCode.Forbidden, (await creator.PutAsJsonAsync("/api/admin/settings/hijri-offset", new { offset = 1 })).StatusCode);

        // Global rankings, other group rankings, ungrouped rankings, and global congrats
        Assert.Equal(HttpStatusCode.Forbidden, (await creator.GetAsync("/api/admin/rankings/1448/8")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await creator.GetAsync($"/api/admin/rankings/1448/8?groupId={otherGroup.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await creator.PostAsJsonAsync("/api/admin/rankings/1448/7/send-congrats", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await creator.PostAsJsonAsync($"/api/admin/rankings/1448/7/send-congrats?groupId={otherGroup.Id}", new { })).StatusCode);

        // Broadcasts to all users, messages to other group or outsiders
        Assert.Equal(HttpStatusCode.Forbidden, (await creator.PostAsJsonAsync("/api/admin/messages", new { target = "all", kind = "admin", body = "hi" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await creator.PostAsJsonAsync("/api/admin/messages", new { target = "group", groupId = otherGroup.Id, kind = "admin", body = "hi" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await creator.PostAsJsonAsync("/api/admin/messages", new { target = "users", userIds = new[] { outsiderId }, kind = "admin", body = "hi" })).StatusCode);

        // Ungrouped (groupId=none) and cross-group queries
        Assert.Equal(HttpStatusCode.Forbidden, (await creator.GetAsync("/api/admin/users?groupId=none")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await creator.GetAsync("/api/admin/overview?groupId=none")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await creator.GetAsync("/api/admin/inactive?groupId=none")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await creator.GetAsync($"/api/admin/users?groupId={otherGroup.Id}")).StatusCode);

        // Admins management (SuperAdminOnly)
        Assert.Equal(HttpStatusCode.Forbidden, (await creator.GetAsync("/api/admin/admins")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await creator.PostAsJsonAsync("/api/admin/admins", new { email = "otheruser@x.com", groupIds = new[] { ownGroupId } })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await creator.PutAsJsonAsync($"/api/admin/admins/{creatorId}/groups", new { groupIds = new[] { ownGroupId, otherGroup.Id } })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await creator.DeleteAsync($"/api/admin/admins/{creatorId}")).StatusCode);

        // SuperAdmin-only group mutations & cross-group regenerate
        Assert.Equal(HttpStatusCode.Forbidden, (await creator.PostAsJsonAsync("/api/admin/groups", new { name = "x", kind = "mosque", congratsTopN = 10 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await creator.PutAsJsonAsync($"/api/admin/groups/{ownGroupId}", new { name = "x", kind = "mosque", isActive = false, congratsTopN = 10 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await creator.DeleteAsync($"/api/admin/groups/{ownGroupId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await creator.DeleteAsync($"/api/admin/groups/{ownGroupId}/admins/{creatorId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await creator.PostAsync($"/api/admin/groups/{otherGroup.Id}/regenerate-code", null)).StatusCode);
    }
}
