using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using RegalElfajr.Api.Features.Admin;

namespace RegalElfajr.Tests.Admin;

/// <summary>Guards against a new admin endpoint without a DB-backed policy, and against cookie-claim roles.</summary>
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
}
