using RegalElfajr.Api.Features.Admin;
using RegalElfajr.Api.Features.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.ResponseCompression;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Features.Push;
using RegalElfajr.Api.Features.Rankings;
using RegalElfajr.Api.Features.Security;

var builder = WebApplication.CreateBuilder(args);

builder.AddAppServerLimits();
builder.Services.Configure<SecurityOptions>(builder.Configuration.GetSection(SecurityOptions.Section));
builder.Services.AddAppErrorHandling();
builder.Services.AddAppSecurityHeaders();

var compressionEnabled = builder.Configuration.GetValue("Compression:Enabled", true);
var compressionMinBytes = builder.Configuration.GetValue("Compression:MinSizeBytes", 1024);
if (compressionEnabled)
{
    builder.Services.AddResponseCompression(o =>
    {
        o.EnableForHttps = true;
        o.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(["application/json"]);
        o.Providers.Add<BrotliCompressionProvider>();
        o.Providers.Add<GzipCompressionProvider>();
    });
    builder.Services.Configure<BrotliCompressionProviderOptions>(o => o.Level = System.IO.Compression.CompressionLevel.Fastest);
    builder.Services.Configure<GzipCompressionProviderOptions>(o => o.Level = System.IO.Compression.CompressionLevel.Fastest);
}

// Connection string comes from user-secrets (dev) or the host's environment (prod), never appsettings.
builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("Default")));

builder.Services.AddAppIdentity();
builder.Services.AddControllers().ConfigureApiBehaviorOptions(o =>
    o.InvalidModelStateResponseFactory = AuthModelErrors.Respond);
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<RegalElfajr.Api.Features.Admin.AdminManagementService>();
builder.Services.AddSingleton<RegalElfajr.Api.Features.Messages.MessagePushQueue>();
builder.Services.AddSingleton<RegalElfajr.Api.Features.Messages.RecipientTokenService>();
builder.Services.AddScoped<RegalElfajr.Api.Features.Messages.MessageService>();
builder.Services.AddScoped<RegalElfajr.Api.Features.Messages.EncouragementService>();
builder.Services.AddScoped<RegalElfajr.Api.Features.Messages.MessagePushDispatcher>();
builder.Services.AddHostedService<RegalElfajr.Api.Features.Messages.MessagePushService>();
builder.Services.AddScoped<RegalElfajr.Api.Features.Admin.AdminQueryService>();
builder.Services.AddScoped<RegalElfajr.Api.Features.Groups.GroupService>();
builder.Services.Configure<RegalElfajr.Api.Features.Admin.SuperAdminOptions>(builder.Configuration.GetSection(RegalElfajr.Api.Features.Admin.SuperAdminOptions.Section));
builder.Services.Configure<RegalElfajr.Api.Features.Logs.SyncOptions>(builder.Configuration.GetSection(RegalElfajr.Api.Features.Logs.SyncOptions.Section));
builder.Services.AddScoped<RegalElfajr.Api.Features.Logs.LogSyncService>();
builder.Services.AddOpenApi();

// Web Push reminders. Keys come from user-secrets / environment, never appsettings.
builder.Services.Configure<PushOptions>(builder.Configuration.GetSection(PushOptions.Section));
var diagnosticLogPath = builder.Configuration["Push:DiagnosticLogPath"];
if (!string.IsNullOrWhiteSpace(diagnosticLogPath))
{
    builder.Logging.AddProvider(new RollingFileLoggerProvider(diagnosticLogPath));
}
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient(WebPushSender.HttpClientName, c => c.Timeout = TimeSpan.FromSeconds(10));
builder.Services.AddSingleton<PrayerDayCache>();
builder.Services.AddSingleton<PushTickCoordinator>();
builder.Services.AddSingleton<IPushSender, WebPushSender>();
builder.Services.AddScoped<IPushSubscriptionStore, EfPushSubscriptionStore>();
builder.Services.AddScoped<PushSubscriptionService>();
builder.Services.AddScoped<PushDispatcher>();
builder.Services.AddHostedService<PushReminderService>();

builder.Services.AddApiConcurrencyLimit();
builder.Services.AddAppRateLimiting();
builder.Services.AddSingleton<RecoveryAttemptLimiter>();
builder.Services.AddSingleton<LeaderboardCache>();
builder.Services.AddSingleton<RankingLedgerCounter>();
builder.Services.AddSingleton<IRankingFinalizer, RankingFinalizer>();
builder.Services.AddScoped<AppSettingsService>();
builder.Services.AddScoped<RankingCalendar>();
builder.Services.AddScoped<MonthlyUserStatService>();
builder.Services.AddScoped<RankingService>();
builder.Services.AddScoped<CongratsService>();
if (!builder.Environment.IsEnvironment("Testing") && !builder.Environment.IsEnvironment(E2EDatabase.Environment))
{
    builder.Services.AddHostedService<RankingFinalizerService>();
    builder.Services.AddHostedService<MonthlyUserStatRebuildService>();
}

var app = builder.Build();
if (app.Environment.IsEnvironment(E2EDatabase.Environment)) await E2EDatabase.ResetAsync(app);
if (!app.Environment.IsEnvironment("Testing")) await IdentitySeeder.RunAtStartupAsync(app);

// Order matters: headers survive errors, static files skip the limiter, the limiter runs after auth.
app.UseAppSecurityHeaders();
app.UseAppErrorHandling();
app.UseApiConcurrencyLimit();
if (compressionEnabled)
{
    app.UseWhen(
        ctx => compressionMinBytes <= 0 || !ctx.Request.Path.StartsWithSegments("/api")
            || ctx.Request.Path.StartsWithSegments("/api/leaderboard")
            || ctx.Request.Path.StartsWithSegments("/api/sync"),
        branch => branch.UseResponseCompression());
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

app.UseHttpsRedirection();

app.UseDefaultFiles();
app.UseStaticFiles(StaticCacheSetup.FileOptions);

// Missing file-like paths (e.g. /robots.txt, /wp-login.php) miss both static files and the nonfile SPA fallback;
// return 404 here before auth/fallback policy turns them into 401.
app.Use(async (ctx, next) =>
{
    if (ctx.GetEndpoint() is null)
    {
        ctx.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    await next();
});

app.UseApiHeaderCheck();
app.UseRequestTimeouts();

app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapControllers();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();

// Unknown API routes return 404, not the SPA's index.html.
app.MapFallback("/api/{**path}", () => Results.NotFound()).AllowAnonymous();
app.MapFallbackToFile("index.html", StaticCacheSetup.FileOptions).AllowAnonymous();

app.Run();

public partial class Program;
