using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using RegalElfajr.Tests.Support;

namespace RegalElfajr.Tests.Admin;

/// <summary>
/// Adding an /api/admin route without an isolation test must fail the build. Each route below is covered in
/// ScopeReadTests, ScopeMessageTests or AdminWritesTests (out-of-scope and plain-user cases).
/// </summary>
public class AdminRouteCatalogTests
{
    private static readonly string[] Covered =
    [
        "api/admin/admins",
        "api/admin/admins/{id:guid}",
        "api/admin/admins/{id:guid}/groups",
        "api/admin/group-reports",
        "api/admin/group-reports/{id:long}/disable-group",
        "api/admin/group-reports/{id:long}/dismiss",
        "api/admin/groups",
        "api/admin/groups/{id:guid}",
        "api/admin/groups/{id:guid}/admins/{userId:guid}",
        "api/admin/groups/{id:guid}/encourage-inactive",
        "api/admin/groups/{id:guid}/regenerate-code",
        "api/admin/inactive",
        "api/admin/me",
        "api/admin/messages",
        "api/admin/overview",
        "api/admin/push/status",
        "api/admin/rankings/{hy:int}/{hm:int}",
        "api/admin/rankings/{hy:int}/{hm:int}/send-congrats",
        "api/admin/settings/hijri-offset",
        "api/admin/system/db-size",
        "api/admin/templates",
        "api/admin/templates/{id:int}",
        "api/admin/users",
        "api/admin/users/{id:guid}/report",
        "api/admin/users/{id:guid}/reset-password",
    ];

    [Fact]
    public void Every_admin_route_has_an_isolation_case()
    {
        using var factory = new ApiFactory(useSqlite: false);
        var routes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Select(e => e.RoutePattern.RawText!.TrimStart('/'))
            .Where(r => r.StartsWith("api/admin", StringComparison.Ordinal)).Distinct().Order().ToArray();
        Assert.Equal(Covered.Order().ToArray(), routes);
    }
}
