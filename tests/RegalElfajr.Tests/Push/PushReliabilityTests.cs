using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Domain.Prayer;
using RegalElfajr.Api.Features.Admin;
using RegalElfajr.Api.Features.Auth;
using RegalElfajr.Api.Features.Push;
using RegalElfajr.Tests.Support;
using PrayerEnum = RegalElfajr.Api.Domain.Prayer.Prayer;

namespace RegalElfajr.Tests.Push;

public sealed class PushReliabilityTests
{
    private const string DispatchKey = "super-secret-dispatch-key-for-tests-1234";
    private const string Endpoint1 = "https://fcm.googleapis.com/fcm/send/rel-device-1";
    private const string Endpoint2 = "https://fcm.googleapis.com/fcm/send/rel-device-2";
    private static readonly string ValidP256dh = Convert.ToBase64String(new byte[] { 0x04 }.Concat(new byte[64]).ToArray())
        .TrimEnd('=').Replace('+', '-').Replace('/', '_');
    private static readonly string ValidAuth1 = Convert.ToBase64String(Enumerable.Range(1, 16).Select(i => (byte)i).ToArray())
        .TrimEnd('=').Replace('+', '-').Replace('/', '_');
    private static readonly string ValidAuth2 = Convert.ToBase64String(Enumerable.Range(21, 16).Select(i => (byte)i).ToArray())
        .TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private sealed class CapturingSender(Func<PushTarget, PushSendResult> handler) : IPushSender
    {
        public List<(PushTarget Target, PushMessage Message)> Sent { get; } = [];
        public Task<PushSendResult> SendAsync(PushTarget target, PushMessage message, CancellationToken ct)
        {
            lock (Sent) Sent.Add((target, message));
            return Task.FromResult(handler(target));
        }
    }

    private static ApiFactory CreateFactory(TimeProvider? time = null, IPushSender? sender = null, string? dispatchKey = DispatchKey) =>
        new(
            config: new Dictionary<string, string?>
            {
                ["Push:PublicKey"] = "test-pub-key",
                ["Push:PrivateKey"] = "test-priv-key",
                ["Push:Subject"] = "mailto:test@example.com",
                ["Push:DispatchKey"] = dispatchKey ?? "",
                ["Security:RateLimits:push-dispatch:PermitLimit"] = "10",
            },
            time: time,
            services: sender is null ? null : s => s.AddSingleton(sender));

    private static PushSubscriptionRequest MakeRequest(
        string endpoint = Endpoint1,
        string? auth = null,
        int? fajr = 0,
        int? azkarAm = 30,
        int? azkarPm = 30,
        string? replacesEndpoint = null,
        string? replacesAuth = null) => new()
    {
        Endpoint = endpoint,
        Keys = new PushKeysDto { P256dh = ValidP256dh, Auth = auth ?? ValidAuth1 },
        Governorate = "cairo",
        TimeZone = "Africa/Cairo",
        Digits = "ar",
        Reminders = new RemindersDto { Fajr = fajr, Dhuhr = 0, Asr = 0, Maghrib = 0, Isha = 0 },
        FajrLogReminder = false,
        Azkar = new AzkarRemindersDto { Am = azkarAm, Pm = azkarPm },
        ReplacesEndpoint = replacesEndpoint,
        ReplacesAuth = replacesAuth,
    };

    [Fact]
    public async Task Dispatch_endpoint_returns_404_when_key_missing_wrong_or_unconfigured_and_200_when_valid()
    {
        using var fUnconf = CreateFactory(dispatchKey: "");
        fUnconf.EnsureDatabase();
        using var cUnconf = fUnconf.CreateApiClient();
        cUnconf.DefaultRequestHeaders.Add("X-Dispatch-Key", DispatchKey);
        Assert.Equal(HttpStatusCode.NotFound, (await cUnconf.PostAsync("/api/push/dispatch", null)).StatusCode);

        using var f = CreateFactory();
        f.EnsureDatabase();
        using var c = f.CreateApiClient();
        Assert.Equal(HttpStatusCode.NotFound, (await c.PostAsync("/api/push/dispatch", null)).StatusCode);

        c.DefaultRequestHeaders.Add("X-Dispatch-Key", "wrong-key");
        Assert.Equal(HttpStatusCode.NotFound, (await c.PostAsync("/api/push/dispatch", null)).StatusCode);

        c.DefaultRequestHeaders.Remove("X-Dispatch-Key");
        c.DefaultRequestHeaders.Add("X-Dispatch-Key", DispatchKey);
        var ok = await c.PostAsync("/api/push/dispatch", null);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var body = await ok.Content.ReadFromJsonAsync<PushDispatchResponse>();
        Assert.True(body!.Ran);
    }

    [Fact]
    public void Payload_builder_sets_title_renotify_and_click_url_for_every_kind()
    {
        var gov = Governorates.Find("cairo")!;
        var tz = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");
        var now = new DateTimeOffset(2026, 12, 19, 3, 13, 0, TimeSpan.Zero);

        var reminders = new (DueReminder R, string Url)[]
        {
            (new DueReminder(ReminderKind.BeforePrayer, PrayerEnum.Fajr, new DateOnly(2026, 12, 19), now, now, 0, TimeSpan.FromMinutes(30), "fajr-1", "fajr", "/today"), "/today"),
            (new DueReminder(ReminderKind.FajrLog, PrayerEnum.Fajr, new DateOnly(2026, 12, 19), now, now, 20, TimeSpan.FromHours(1), "fajrlog-1", "fajr_log", "/today"), "/today"),
            (new DueReminder(ReminderKind.Azkar, PrayerEnum.Fajr, new DateOnly(2026, 12, 19), now, now, 30, TimeSpan.FromHours(1), "azkar_am-1", "azkar_am", "/azkar/am"), "/azkar/am"),
            (new DueReminder(ReminderKind.Azkar, PrayerEnum.Asr, new DateOnly(2026, 12, 19), now, now, 30, TimeSpan.FromHours(1), "azkar_pm-1", "azkar_pm", "/azkar/pm"), "/azkar/pm"),
            (new DueReminder(ReminderKind.ScheduledTest, PrayerEnum.Fajr, new DateOnly(2026, 12, 19), now, now, 0, TimeSpan.FromMinutes(5), "test-1", "test_scheduled", "/account"), "/account"),
        };

        foreach (var (r, expectedUrl) in reminders)
        {
            var json = PushPayload.Build(ReminderCopy.For(r, gov, tz, "ar"), r.Tag, r.Url);
            using var doc = JsonDocument.Parse(json);
            var n = doc.RootElement.GetProperty("notification");
            Assert.False(string.IsNullOrWhiteSpace(n.GetProperty("title").GetString()));
            Assert.True(n.GetProperty("renotify").GetBoolean());
            Assert.Equal(expectedUrl, n.GetProperty("data").GetProperty("onActionClick").GetProperty("default").GetProperty("url").GetString());
        }

        // Direct test payload also uses the exact same builder.
        var directJson = PushPayload.Build(ReminderCopy.Test(), "test", "/account");
        using var directDoc = JsonDocument.Parse(directJson);
        Assert.False(string.IsNullOrWhiteSpace(directDoc.RootElement.GetProperty("notification").GetProperty("title").GetString()));
        Assert.True(directDoc.RootElement.GetProperty("notification").GetProperty("renotify").GetBoolean());
    }

    [Fact]
    public async Task Toggle_paused_ten_times_keeps_same_row_and_endpoint_hash()
    {
        using var f = CreateFactory();
        f.EnsureDatabase();
        using var c = f.CreateApiClient();
        Assert.Equal(HttpStatusCode.NoContent, (await c.PutAsJsonAsync("/api/push/subscription", MakeRequest())).StatusCode);

        Guid originalId;
        byte[] originalHash;
        using (var scope = f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.PushSubscriptions.SingleAsync();
            originalId = row.Id;
            originalHash = row.EndpointHash;
        }

        for (var i = 0; i < 10; i++)
        {
            var paused = i % 2 == 0;
            var res = await c.PostAsJsonAsync("/api/push/paused", new { endpoint = Endpoint1, auth = ValidAuth1, paused });
            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
            var diag = await res.Content.ReadFromJsonAsync<PushDiagnosticResponse>();
            Assert.Equal(paused, diag!.Paused);

            using var scope = f.Services.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<IPushSubscriptionStore>();
            var batch = await store.LoadBatchAsync(null, 50, default);
            Assert.Equal(paused ? 0 : 1, batch.Count);
        }

        using (var scope = f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var row = await db.PushSubscriptions.SingleAsync();
            Assert.Equal(originalId, row.Id);
            Assert.Equal(originalHash, row.EndpointHash);
        }
    }

    [Fact]
    public async Task ReplacesEndpoint_drops_old_row_only_when_auth_matches()
    {
        using var f = CreateFactory();
        f.EnsureDatabase();
        using var c = f.CreateApiClient();

        Assert.Equal(HttpStatusCode.NoContent, (await c.PutAsJsonAsync("/api/push/subscription", MakeRequest(Endpoint1, ValidAuth1))).StatusCode);

        // Wrong ReplacesAuth must NOT delete Endpoint1.
        Assert.Equal(HttpStatusCode.NoContent, (await c.PutAsJsonAsync("/api/push/subscription", MakeRequest(Endpoint2, ValidAuth2, replacesEndpoint: Endpoint1, replacesAuth: ValidAuth2))).StatusCode);
        using (var scope = f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(2, await db.PushSubscriptions.CountAsync());
        }

        // Matching ReplacesAuth deletes Endpoint1.
        Assert.Equal(HttpStatusCode.NoContent, (await c.PutAsJsonAsync("/api/push/subscription", MakeRequest(Endpoint2, ValidAuth2, replacesEndpoint: Endpoint1, replacesAuth: ValidAuth1))).StatusCode);
        using (var scope = f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var kept = await db.PushSubscriptions.SingleAsync();
            Assert.Equal(Endpoint2, kept.Endpoint);
        }
    }

    [Fact]
    public void Fajr_zero_fires_at_adhan_null_is_off_and_azkar_skips_when_logged()
    {
        var date = new DateOnly(2026, 12, 19);
        var day = PrayerCalculator.Compute(date, 30.0444, 31.2357);
        var cairo = TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");
        PrayerDay TimesFor(string _, DateOnly d) => PrayerCalculator.Compute(d, 30.0444, 31.2357);

        var prefsOn = new ReminderPrefs(new Dictionary<PrayerEnum, int> { [PrayerEnum.Fajr] = 0 }, "cairo", cairo, AzkarAmMinutes: 30, AzkarPmMinutes: 30);
        var atAdhan = ReminderScheduler.Due(prefsOn, day.Fajr.AddMinutes(-10), day.Fajr, TimesFor, TimeSpan.FromMinutes(10));
        Assert.Contains(atAdhan.Send, r => r.Kind == ReminderKind.BeforePrayer && r.Prayer == PrayerEnum.Fajr && r.Minutes == 0);

        var prefsOff = new ReminderPrefs(new Dictionary<PrayerEnum, int>(), "cairo", cairo);
        var none = ReminderScheduler.Due(prefsOff, day.Fajr.AddMinutes(-10), day.Fajr.AddMinutes(5), TimesFor, TimeSpan.FromMinutes(10));
        Assert.Empty(none.Send);

        var amDue = ReminderScheduler.Due(prefsOn, day.Fajr, day.Fajr.AddMinutes(30), TimesFor, TimeSpan.FromMinutes(10));
        Assert.Contains(amDue.Send, r => r.Kind == ReminderKind.Azkar && r.Key == "azkar_am" && r.Url == "/azkar/am");

        var prefsLogged = prefsOn with { AzkarAmLoggedOn = day.Date };
        var amSkipped = ReminderScheduler.Due(prefsLogged, day.Fajr, day.Fajr.AddMinutes(30), TimesFor, TimeSpan.FromMinutes(10));
        Assert.DoesNotContain(amSkipped.Send, r => r.Key == "azkar_am");
        Assert.Equal("alreadyLogged", amSkipped.LastSkipReason);
    }

    [Fact]
    public async Task Test_and_scheduled_test_return_diagnostics_and_scheduled_runs_through_dispatcher()
    {
        var start = new DateTimeOffset(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);
        var clock = new FakeTimeProvider(start);
        var sender = new CapturingSender(_ => new PushSendResult(PushSendStatus.Sent, 201));
        using var f = CreateFactory(time: clock, sender: sender);
        f.EnsureDatabase();
        using var c = f.CreateApiClient();
        c.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Linux; Android 14) AppleWebKit/537.36 Chrome/159.0.0.0 Mobile Safari/537.36");

        Assert.Equal(HttpStatusCode.NoContent, (await c.PutAsJsonAsync("/api/push/subscription", MakeRequest())).StatusCode);

        var direct = await c.PostAsJsonAsync("/api/push/test", new { endpoint = Endpoint1, auth = ValidAuth1 });
        Assert.Equal(HttpStatusCode.Accepted, direct.StatusCode);
        var dBody = await direct.Content.ReadFromJsonAsync<PushDiagnosticResponse>();
        Assert.Equal("direct", dBody!.Path);
        Assert.Equal(201, dBody.Status);
        Assert.Equal(8, dBody.SubscriptionId.Length);
        Assert.NotNull(dBody.NextReminderAt);

        var sched = await c.PostAsJsonAsync("/api/push/test-scheduled", new { endpoint = Endpoint1, auth = ValidAuth1 });
        Assert.Equal(HttpStatusCode.Accepted, sched.StatusCode);
        var sBody = await sched.Content.ReadFromJsonAsync<PushDiagnosticResponse>();
        Assert.Equal("scheduled", sBody!.Path);
        Assert.NotNull(sBody.ScheduledFor);

        clock.Advance(TimeSpan.FromMinutes(3));
        c.DefaultRequestHeaders.Add("X-Dispatch-Key", DispatchKey);
        var dispatch = await c.PostAsync("/api/push/dispatch", null);
        Assert.Equal(HttpStatusCode.OK, dispatch.StatusCode);
        var dispBody = await dispatch.Content.ReadFromJsonAsync<PushDispatchResponse>();
        Assert.Equal(1, dispBody!.Sent);

        using var scope = f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var row = await db.PushSubscriptions.SingleAsync();
        Assert.Null(row.ScheduledTestAt);
        Assert.Equal("Android Chrome 159", row.DeviceHint);
        Assert.Equal("sent:201", row.LastSendStatus);
    }

    [Fact]
    public async Task Admin_push_status_is_super_admin_only_and_hides_raw_endpoints()
    {
        using var f = CreateFactory();
        f.EnsureDatabase();
        using var anon = f.CreateApiClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/admin/push/status")).StatusCode);

        using var userClient = f.CreateApiClient();
        var user = await userClient.RegisterAsync("member-push@example.com");
        Assert.Equal(HttpStatusCode.Forbidden, (await userClient.GetAsync("/api/admin/push/status")).StatusCode);

        using (var scope = f.Services.CreateScope())
        {
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
            await roles.CreateAsync(new IdentityRole<Guid>("SuperAdmin"));
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            await users.AddToRoleAsync((await users.FindByIdAsync(user.User.Id.ToString()))!, "SuperAdmin");
        }

        Assert.Equal(HttpStatusCode.NoContent, (await userClient.PutAsJsonAsync("/api/push/subscription", MakeRequest())).StatusCode);
        var res = await userClient.GetAsync("/api/admin/push/status");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var raw = await res.Content.ReadAsStringAsync();
        Assert.DoesNotContain(Endpoint1, raw);
        Assert.DoesNotContain(ValidAuth1, raw);
        var parsed = JsonSerializer.Deserialize<AdminPushStatusResponse>(raw, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        Assert.Equal(1, parsed!.TotalSubscriptions);
        Assert.Equal("fcm", parsed.Devices.Single().PushHost);
    }

    [Fact]
    public void DeviceHintParser_extracts_coarse_hint_and_host_label()
    {
        Assert.Equal("Android Chrome 159", DeviceHintParser.Parse("Mozilla/5.0 (Linux; Android 14) Chrome/159.0 Mobile Safari/537.36"));
        Assert.Equal("iPhone Safari 18", DeviceHintParser.Parse("Mozilla/5.0 (iPhone; CPU iPhone OS 18_0) Version/18.0 Mobile/15E148 Safari/604.1"));
        Assert.Equal("fcm", DeviceHintParser.PushHostLabel("https://fcm.googleapis.com/fcm/send/abc"));
        Assert.Equal("apple", DeviceHintParser.PushHostLabel("https://web.push.apple.com/xyz"));
        Assert.Equal("mozilla", DeviceHintParser.PushHostLabel("https://updates.push.services.mozilla.com/xyz"));
    }
}
