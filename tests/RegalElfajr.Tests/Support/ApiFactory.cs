using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RegalElfajr.Api.Data;

namespace RegalElfajr.Tests.Support;

/// <summary>
/// Runs the real app in the <c>Testing</c> environment, so the developer's user-secrets (real database, real keys)
/// are never loaded. NEVER pass "Development": the API has a UserSecretsId. With <paramref name="useSqlite"/> the
/// database is an in-memory SQLite connection. <paramref name="probes"/> adds the test-only /api/_probe/* endpoints.
/// </summary>
public sealed class ApiFactory(
    bool useSqlite = true,
    Dictionary<string, string?>? config = null,
    string environment = "Testing",
    bool probes = false,
    TimeProvider? time = null,
    Action<IServiceCollection>? services = null) : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _conn = new("DataSource=:memory:");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        if (environment == "Development") throw new InvalidOperationException("Never run tests in Development: it loads real user-secrets.");
        builder.UseEnvironment(environment);
        builder.ConfigureAppConfiguration((_, c) =>
        {
            var values = new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = null,
                ["Push:PublicKey"] = "",
                ["Push:PrivateKey"] = "",
                ["Push:Subject"] = "",
            };
            foreach (var (k, v) in config ?? []) values[k] = v;
            c.AddInMemoryCollection(values);
        });

        builder.ConfigureServices(s =>
        {
            // TestServer has no remote IP: the X-Test-Remote-Ip header sets it, before ForwardedHeaders.
            s.AddTransient<IStartupFilter, FakeRemoteIpStartupFilter>();
            if (probes) s.AddControllers().AddApplicationPart(typeof(ProbeController).Assembly);
            if (time is not null)
            {
                s.RemoveAll<TimeProvider>();
                s.AddSingleton(time);
            }
            services?.Invoke(s);
        });

        if (!useSqlite) return;
        _conn.Open();
        builder.ConfigureServices(s =>
        {
            s.RemoveAll<DbContextOptions<AppDbContext>>();
            s.RemoveAll(typeof(IDbContextOptionsConfiguration<AppDbContext>));
            s.AddDbContext<AppDbContext>(o => o.UseSqlite(_conn));
        });
    }

    /// <summary>Creates the schema (SQLite only).</summary>
    public void EnsureDatabase()
    {
        using var scope = Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreated();
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _conn.Dispose();
    }
}

/// <summary>Sets <c>Connection.RemoteIpAddress</c> from <c>X-Test-Remote-Ip</c> as the first middleware.</summary>
internal sealed class FakeRemoteIpStartupFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(async (ctx, nextMiddleware) =>
        {
            if (ctx.Request.Headers.TryGetValue("X-Test-Remote-Ip", out var ip) && IPAddress.TryParse(ip.ToString(), out var parsed))
                ctx.Connection.RemoteIpAddress = parsed;
            await nextMiddleware();
        });
        next(app);
    };
}

public static class ApiFactoryExtensions
{
    /// <summary>A client that sends the custom header the API requires on unsafe calls (CSRF protection).</summary>
    public static HttpClient CreateApiClient(this ApiFactory factory)
    {
        // https, because the auth cookie is Secure and a CookieContainer never sends it back over http.
        var client = factory.CreateClient(new() { HandleCookies = true, BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Add("X-Requested-With", "XMLHttpRequest");
        return client;
    }

    /// <summary>Like <see cref="CreateApiClient"/> but over https, so Secure cookies and HSTS behave like production.</summary>
    public static HttpClient CreateHttpsClient(this ApiFactory factory, string host = "regal.test")
    {
        var client = factory.CreateClient(new() { HandleCookies = true, BaseAddress = new Uri($"https://{host}") });
        client.DefaultRequestHeaders.Add("X-Requested-With", "XMLHttpRequest");
        return client;
    }
}
