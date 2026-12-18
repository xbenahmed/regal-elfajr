using System.Reflection;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Http.Timeouts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using RegalElfajr.Api.Features.Push;
using RegalElfajr.Tests.Support;

namespace RegalElfajr.Tests.Security;

// Decision 11: body 1 MB (Kestrel, IIS, forms); headers 32 KB / 100; header timeout 15 s; keep-alive 60 s;
// 2,000 connections; request timeout 30 s -> 504; no Server header. Push keeps 8192 bytes.
public class ServerLimitsTests : IClassFixture<ServerLimitsFactoryFixture>
{
    private const long OneMegabyte = 1_048_576;
    private readonly ServerLimitsFactoryFixture _fixture;

    public ServerLimitsTests(ServerLimitsFactoryFixture fixture) => _fixture = fixture;

    private IServiceProvider Services => _fixture.Factory.Services;

    [Fact]
    public void Kestrel_DoesNotSendServerHeader()
    {
        Assert.False(Kestrel().AddServerHeader);
    }

    [Fact]
    public void Kestrel_BodyLimitIsOneMegabyte()
    {
        Assert.Equal<long?>(OneMegabyte, Kestrel().Limits.MaxRequestBodySize);
    }

    [Fact]
    public void Kestrel_HeaderLimitsAreSet()
    {
        var limits = Kestrel().Limits;
        Assert.Equal(32768, limits.MaxRequestHeadersTotalSize);
        Assert.Equal(100, limits.MaxRequestHeaderCount);
        Assert.Equal(8192, limits.MaxRequestLineSize);
    }

    [Fact]
    public void Kestrel_TimeoutsAreSet()
    {
        var limits = Kestrel().Limits;
        Assert.Equal(TimeSpan.FromSeconds(15), limits.RequestHeadersTimeout);
        Assert.Equal(TimeSpan.FromSeconds(60), limits.KeepAliveTimeout);
    }

    [Fact]
    public void Kestrel_ConnectionLimitsAreSet()
    {
        var limits = Kestrel().Limits;
        Assert.Equal<long?>(2000, limits.MaxConcurrentConnections);
        Assert.Equal<long?>(100, limits.MaxConcurrentUpgradedConnections);
    }

    [Fact]
    public void Iis_BodyLimitIsOneMegabyte()
    {
        // The test project does not reference Microsoft.AspNetCore.Server.IIS directly, so the
        // options type is resolved by name from the shared framework. The value is still read from DI.
        var iisAssembly = System.Reflection.Assembly.Load("Microsoft.AspNetCore.Server.IIS");
        var iisType = iisAssembly.GetTypes().Single(t => t.Name == "IISServerOptions");
        var optionsType = typeof(IOptions<>).MakeGenericType(iisType);
        var options = Services.GetRequiredService(optionsType);
        var value = optionsType.GetProperty("Value")!.GetValue(options)!;
        var bodyLimit = (long?)iisType.GetProperty("MaxRequestBodySize")!.GetValue(value);

        Assert.Equal<long?>(OneMegabyte, bodyLimit);
    }

    [Fact]
    public void Forms_MultipartLimitIsOneMegabyte()
    {
        var form = Services.GetRequiredService<IOptions<FormOptions>>().Value;
        Assert.Equal(OneMegabyte, form.MultipartBodyLengthLimit);
    }

    [Fact]
    public void RequestTimeouts_DefaultPolicyIs30SecondsWith504()
    {
        var timeouts = Services.GetRequiredService<IOptions<RequestTimeoutOptions>>().Value;
        Assert.NotNull(timeouts.DefaultPolicy);
        Assert.Equal(TimeSpan.FromSeconds(30), timeouts.DefaultPolicy!.Timeout);
        Assert.Equal(504, timeouts.DefaultPolicy.TimeoutStatusCode);
    }

    [Fact]
    public void NoEndpoint_DisablesRequestSizeLimit()
    {
        var offenders = AppTypes()
            .SelectMany(t => AttributesOn(t).Concat(t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .SelectMany(AttributesOn)))
            .Where(a => a is DisableRequestSizeLimitAttribute)
            .Select(a => a.GetType().FullName)
            .ToList();

        Assert.Empty(offenders);
    }

    [Fact]
    public void EveryRequestSizeLimit_IsAtMostOneMegabyte()
    {
        var limits = AppTypes()
            .SelectMany(t => AttributesOn(t).Concat(t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .SelectMany(AttributesOn)))
            .OfType<IRequestSizeLimitMetadata>()
            .Select(m => m.MaxRequestBodySize)
            .ToList();

        Assert.All(limits, value => Assert.True(value is null || value <= OneMegabyte, $"Request size limit {value} exceeds 1 MB."));
    }

    [Fact]
    public void PushController_KeepsEightKilobyteLimit()
    {
        var limit = typeof(PushController).GetCustomAttributes(typeof(RequestSizeLimitAttribute), inherit: true)
            .OfType<IRequestSizeLimitMetadata>()
            .Single();

        Assert.Equal<long?>(8192, limit.MaxRequestBodySize);
    }

    private KestrelServerOptions Kestrel() => Services.GetRequiredService<IOptions<KestrelServerOptions>>().Value;

    private static IEnumerable<Type> AppTypes() =>
        typeof(Program).Assembly.GetTypes();

    private static IEnumerable<Attribute> AttributesOn(MemberInfo member) =>
        member.GetCustomAttributes(inherit: true).OfType<Attribute>();
}

/// <summary>Shares one factory (no SQLite, Testing environment) across the server-limit tests.</summary>
public sealed class ServerLimitsFactoryFixture : IDisposable
{
    public ApiFactory Factory { get; } = new(useSqlite: false);

    public void Dispose() => Factory.Dispose();
}
