using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;
using RegalElfajr.Tests.Support;
using static RegalElfajr.Tests.Support.AccountTestHelpers;

namespace RegalElfajr.Tests.Auth;

public sealed class AuthApiTests : IDisposable
{
    private readonly ApiFactory _factory = new(probes: false);
    private readonly HttpClient _client;

    public AuthApiTests()
    {
        _factory.EnsureDatabase();
        _client = _factory.CreateApiClient();
    }

    public void Dispose() { _client.Dispose(); _factory.Dispose(); }

    private async Task<(string Code, string Detail)> ProblemOf(HttpResponseMessage response)
    {
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = doc.RootElement;
        return (root.GetProperty("code").GetString()!, root.TryGetProperty("title", out var t) ? t.GetString()! : "");
    }

    private async Task<AppUser> UserByEmail(string email)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.AsNoTracking().SingleAsync(u => u.Email == email);
    }

    [Fact]
    public async Task Register_creates_the_account_sets_a_secure_cookie_and_returns_the_code_once()
    {
        var response = await _client.PostRegister("a@example.com", profile: Profile(showOnLeaderboard: false));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var cookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("__Host-rf_auth=")).ToLowerInvariant();
        Assert.Contains("httponly", cookie);
        Assert.Contains("secure", cookie);
        Assert.Contains("samesite=lax", cookie);

        var body = (await response.Content.ReadFromJsonAsync<RegalElfajr.Api.Features.Auth.AuthResponse>())!;
        Assert.Matches(new Regex("^FJR-[0-9A-HJKMNP-TV-Z]{4}-[0-9A-HJKMNP-TV-Z]{4}$"), body.RecoveryCode);
        Assert.Equal("a@example.com", body.User.Email);
        Assert.Equal("cairo", body.User.Profile.Governorate);
        Assert.Equal(new[] { "fajr", "dhuhr", "quran" }, body.User.Profile.EnabledHabits.Order(StringComparer.Ordinal).Reverse().Reverse().OrderBy(x => new[] { "fajr", "dhuhr", "quran" }.ToList().IndexOf(x)).ToArray());
        Assert.Equal(5, body.User.Profile.QuranGoal);
        Assert.False(body.User.Profile.ShowOnLeaderboard);
        Assert.Equal("light", body.User.Profile.Theme);

        var user = await UserByEmail("a@example.com");
        Assert.False(user.ShowOnLeaderboard);
        Assert.NotNull(user.RecoveryCodeHash);
        Assert.DoesNotContain(body.RecoveryCode!.Replace("FJR-", "").Replace("-", ""), user.RecoveryCodeHash, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Register_stores_the_leaderboard_choice_as_sent()
    {
        await _client.RegisterAsync("yes@example.com", showOnLeaderboard: true);
        Assert.True((await UserByEmail("yes@example.com")).ShowOnLeaderboard);
    }

    [Fact]
    public async Task Register_stores_explicit_theme_choice()
    {
        var response = await _client.PostRegister("dark@example.com", profile: Profile(theme: "dark"));
        response.EnsureSuccessStatusCode();
        var body = (await response.Content.ReadFromJsonAsync<RegalElfajr.Api.Features.Auth.AuthResponse>())!;
        Assert.Equal("dark", body.User.Profile.Theme);
        Assert.Equal("dark", (await UserByEmail("dark@example.com")).Theme);
    }

    [Theory]
    [InlineData("missing-show", "invalid_input")]
    [InlineData("short-password", "weak_password")]
    [InlineData("bad-avatar", "invalid_input")]
    [InlineData("short-name", "invalid_input")]
    [InlineData("long-name", "invalid_input")]
    [InlineData("bad-governorate", "invalid_input")]
    [InlineData("bad-habit", "invalid_input")]
    [InlineData("bad-theme", "invalid_input")]
    public async Task Invalid_registrations_are_400_with_a_code(string kind, string expectedCode)
    {
        var password = kind == "short-password" ? "1234567" : Password;
        object profile = kind switch
        {
            "missing-show" => Profile(showOnLeaderboard: null),
            "bad-avatar" => Profile(avatar: "av9"),
            "short-name" => Profile(name: "ا"),
            "long-name" => Profile(name: new string('ا', 41)),
            "bad-governorate" => Profile(governorate: "atlantis"),
            "bad-habit" => Profile(habits: ["fajr", "teleport"]),
            "bad-theme" => Profile(theme: "neon"),
            _ => Profile(),
        };
        var response = await _client.PostRegister($"{kind}@example.com", password, profile);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(expectedCode, (await ProblemOf(response)).Code);
    }

    [Fact]
    public async Task The_same_email_in_another_case_is_a_conflict()
    {
        await _client.RegisterAsync("Same@Example.com");
        var response = await _factory.CreateApiClient().PostRegister("same@EXAMPLE.com");
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("email_taken", (await ProblemOf(response)).Code);
    }

    [Fact]
    public async Task Me_follows_the_session()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/auth/me")).StatusCode);
        await _client.RegisterAsync("me@example.com");
        var me = await _client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.Equal("me@example.com", (await me.Content.ReadFromJsonAsync<RegalElfajr.Api.Features.Auth.AuthResponse>())!.User.Email);

        Assert.Equal(HttpStatusCode.NoContent, (await _client.PostAsJsonAsync("/api/auth/logout", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_look_the_same()
    {
        await _client.RegisterAsync("login@example.com");
        using var other = _factory.CreateApiClient();
        var wrong = await other.PostLogin("login@example.com", "not-the-password");
        var unknown = await other.PostLogin("nobody@example.com", "not-the-password");
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        Assert.Equal(await ProblemOf(wrong), await ProblemOf(unknown));
        Assert.Equal("invalid_credentials", (await ProblemOf(wrong)).Code);
    }

    [Fact]
    public async Task Login_works_and_five_failures_lock_the_account()
    {
        await _client.RegisterAsync("lock@example.com");
        using var other = _factory.CreateApiClient();
        Assert.Equal(HttpStatusCode.OK, (await other.PostLogin("lock@example.com")).StatusCode);

        using var attacker = _factory.CreateApiClient();
        for (var i = 0; i < 4; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await attacker.PostLogin("lock@example.com", "wrong-" + i)).StatusCode);
        await attacker.PostLogin("lock@example.com", "wrong-5");

        var locked = await attacker.PostLogin("lock@example.com");
        Assert.Equal(HttpStatusCode.TooManyRequests, locked.StatusCode);
        Assert.Equal("locked_out", (await ProblemOf(locked)).Code);
        Assert.True(locked.Headers.Contains("Retry-After"));
    }

    [Fact]
    public async Task Change_password_needs_the_current_one()
    {
        await _client.RegisterAsync("pw@example.com");
        var wrong = await _client.PostAsJsonAsync("/api/auth/change-password", new { currentPassword = "nope-nope", newPassword = "brand-new-1" });
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal("wrong_password", (await ProblemOf(wrong)).Code);

        var weak = await _client.PostAsJsonAsync("/api/auth/change-password", new { currentPassword = Password, newPassword = "short" });
        Assert.Equal("weak_password", (await ProblemOf(weak)).Code);

        Assert.Equal(HttpStatusCode.NoContent, (await _client.PostAsJsonAsync("/api/auth/change-password", new { currentPassword = Password, newPassword = "brand-new-1" })).StatusCode);
        using var other = _factory.CreateApiClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await other.PostLogin("pw@example.com", Password)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await other.PostLogin("pw@example.com", "brand-new-1")).StatusCode);
    }

    [Fact]
    public async Task Recover_with_the_right_code_resets_the_password_and_issues_a_new_code()
    {
        var registered = await _client.RegisterAsync("rec@example.com");
        using var other = _factory.CreateApiClient();

        var response = await other.PostAsJsonAsync("/api/auth/recover", new { email = "rec@example.com", recoveryCode = registered.RecoveryCode!.ToLowerInvariant(), newPassword = "recovered-1" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<RegalElfajr.Api.Features.Auth.AuthResponse>())!;
        Assert.NotEqual(registered.RecoveryCode, body.RecoveryCode);
        Assert.Equal(HttpStatusCode.OK, (await other.GetAsync("/api/auth/me")).StatusCode); // signed in

        using var third = _factory.CreateApiClient();
        Assert.Equal(HttpStatusCode.OK, (await third.PostLogin("rec@example.com", "recovered-1")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await third.PostLogin("rec@example.com", Password)).StatusCode);

        // The old code is dead.
        var again = await _factory.CreateApiClient().PostAsJsonAsync("/api/auth/recover", new { email = "rec@example.com", recoveryCode = registered.RecoveryCode, newPassword = "another-pass-1" });
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        Assert.Equal("invalid_recovery", (await ProblemOf(again)).Code);
    }

    [Fact]
    public async Task Recover_clears_a_lockout()
    {
        var registered = await _client.RegisterAsync("rl@example.com");
        using var attacker = _factory.CreateApiClient();
        for (var i = 0; i < 5; i++) await attacker.PostLogin("rl@example.com", "wrong-" + i);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await attacker.PostLogin("rl@example.com")).StatusCode);

        var recovered = await attacker.PostAsJsonAsync("/api/auth/recover", new { email = "rl@example.com", recoveryCode = registered.RecoveryCode, newPassword = "recovered-1" });
        Assert.Equal(HttpStatusCode.OK, recovered.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _factory.CreateApiClient().PostLogin("rl@example.com", "recovered-1")).StatusCode);
    }

    [Fact]
    public async Task Wrong_code_and_unknown_email_look_the_same_and_guessing_is_limited()
    {
        var registered = await _client.RegisterAsync("guess@example.com");
        using var guesser = _factory.CreateApiClient();

        var wrong = await guesser.PostAsJsonAsync("/api/auth/recover", new { email = "guess@example.com", recoveryCode = "FJR-AAAA-BBBB", newPassword = "recovered-1" });
        var unknown = await guesser.PostAsJsonAsync("/api/auth/recover", new { email = "ghost@example.com", recoveryCode = "FJR-AAAA-BBBB", newPassword = "recovered-1" });
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal(await ProblemOf(wrong), await ProblemOf(unknown));

        for (var i = 0; i < 4; i++)
            await guesser.PostAsJsonAsync("/api/auth/recover", new { email = "guess@example.com", recoveryCode = $"FJR-AAAA-BBB{i}", newPassword = "recovered-1" });

        // Even the right code is refused once the limit is hit.
        var blocked = await guesser.PostAsJsonAsync("/api/auth/recover", new { email = "guess@example.com", recoveryCode = registered.RecoveryCode, newPassword = "recovered-1" });
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.Equal("rate_limited", (await ProblemOf(blocked)).Code);
        Assert.True(blocked.Headers.Contains("Retry-After"));
    }

    [Fact]
    public async Task A_new_recovery_code_needs_the_password_and_kills_the_old_one()
    {
        var registered = await _client.RegisterAsync("new@example.com");
        var wrong = await _client.PostAsJsonAsync("/api/auth/recovery-code", new { password = "nope-nope" });
        Assert.Equal("wrong_password", (await ProblemOf(wrong)).Code);

        var ok = await _client.PostAsJsonAsync("/api/auth/recovery-code", new { password = Password });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var fresh = (await ok.Content.ReadFromJsonAsync<RegalElfajr.Api.Features.Auth.RecoveryCodeResponse>())!.RecoveryCode;
        Assert.NotEqual(registered.RecoveryCode, fresh);

        using var other = _factory.CreateApiClient();
        Assert.Equal(HttpStatusCode.BadRequest, (await other.PostAsJsonAsync("/api/auth/recover", new { email = "new@example.com", recoveryCode = registered.RecoveryCode, newPassword = "recovered-1" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await other.PostAsJsonAsync("/api/auth/recover", new { email = "new@example.com", recoveryCode = fresh, newPassword = "recovered-1" })).StatusCode);
    }

    [Fact]
    public async Task Delete_account_removes_the_user_and_everything_under_it()
    {
        var registered = await _client.RegisterAsync("del@example.com");
        var id = registered.User.Id;
        var otherUser = await _factory.CreateApiClient().RegisterAsync("keep@example.com");
        var otherId = otherUser.User.Id;

        Guid groupId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var group = new RegalElfajr.Api.Domain.Group { Id = Guid.NewGuid(), Name = "مسجد النور", InviteCode = "NOOR-7K2MQ", CreatedAt = DateTimeOffset.UtcNow };
            groupId = group.Id;
            db.Groups.Add(group);
            db.RankingMonths.Add(new RankingMonth
            {
                HijriYear = 1448,
                HijriMonth = 7,
                FromDate = new DateOnly(2026, 12, 10),
                ToDate = new DateOnly(2027, 1, 8),
                HijriOffset = 0,
                FinalizedAt = DateTimeOffset.UtcNow,
                RankedUsers = 2,
            });
            var congrats = new Message
            {
                ToUserId = id,
                Kind = MessageKind.Congrats,
                Title = "مبروك",
                Body = "مبروك يا أحمد",
                CreatedAt = DateTimeOffset.UtcNow,
            };
            db.Messages.Add(congrats);
            await db.SaveChangesAsync();

            db.MonthlyRankings.AddRange(
                new MonthlyRanking { HijriYear = 1448, HijriMonth = 7, GroupId = null, UserId = id, Rank = 1, FajrMosqueDays = 20, Points = 250, LongestStreak = 10, CongratsSentAt = DateTimeOffset.UtcNow, CongratsMessageId = congrats.Id },
                new MonthlyRanking { HijriYear = 1448, HijriMonth = 7, GroupId = groupId, UserId = id, Rank = 1, FajrMosqueDays = 20, Points = 250, LongestStreak = 10 },
                new MonthlyRanking { HijriYear = 1448, HijriMonth = 7, GroupId = null, UserId = otherId, Rank = 2, FajrMosqueDays = 18, Points = 200, LongestStreak = 8 }
            );
            await db.SaveChangesAsync();
        }

        var wrong = await _client.PostAsJsonAsync("/api/auth/delete-account", new { password = "nope-nope" });
        Assert.Equal("wrong_password", (await ProblemOf(wrong)).Code);

        Assert.Equal(HttpStatusCode.NoContent, (await _client.PostAsJsonAsync("/api/auth/delete-account", new { password = Password })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.GetAsync("/api/auth/me")).StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.False(await db.Users.AnyAsync(u => u.Id == id));
            Assert.False(await db.UserHabits.AnyAsync(h => h.UserId == id));
            Assert.False(await db.DailyLogs.AnyAsync(l => l.UserId == id));
            Assert.False(await db.MonthlyRankings.AnyAsync(r => r.UserId == id));
            Assert.False(await db.Messages.AnyAsync(m => m.ToUserId == id));
            var kept = await db.MonthlyRankings.SingleAsync(r => r.UserId == otherId);
            Assert.Equal(2, kept.Rank);
        }
    }

    [Fact]
    public async Task A_super_admin_cannot_delete_their_account()
    {
        var registered = await _client.RegisterAsync("root@example.com");
        using (var scope = _factory.Services.CreateScope())
        {
            var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
            await roles.CreateAsync(new IdentityRole<Guid>("SuperAdmin"));
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            await users.AddToRoleAsync((await users.FindByIdAsync(registered.User.Id.ToString()))!, "SuperAdmin");
        }
        var response = await _client.PostAsJsonAsync("/api/auth/delete-account", new { password = Password });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("super_admin", (await ProblemOf(response)).Code);
    }

    [Fact]
    public async Task Login_without_the_csrf_header_is_rejected()
    {
        await _client.RegisterAsync("csrf@example.com");
        using var bare = _factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var response = await bare.PostAsJsonAsync("/api/auth/login", new { email = "csrf@example.com", password = Password });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(18, true)]
    [InlineData(21, true)]
    [InlineData(24, true)]
    [InlineData(28, true)]
    [InlineData(15, false)]
    [InlineData(99, false)]
    [InlineData(0, false)]
    public void ProfileRules_validates_zikr_size_allowlist(int? size, bool expected)
    {
        Assert.Equal(expected, RegalElfajr.Api.Features.Auth.ProfileRules.IsValidZikrSize(size));
    }

    [Fact]
    public async Task Register_persists_zikr_size_and_onboarded_at()
    {
        var onboarded = new DateTimeOffset(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);
        var res = await _client.PostAsJsonAsync("/api/auth/register", new
        {
            email = "polish@example.com",
            password = Password,
            profile = new
            {
                displayName = "أحمد",
                avatarKey = "av1",
                governorate = "cairo",
                enabledHabits = new[] { "fajr" },
                quranGoal = 4,
                showOnLeaderboard = false,
                theme = "light",
                zikrSize = 24,
                onboardedAt = onboarded,
            },
        });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var body = await res.Content.ReadFromJsonAsync<RegalElfajr.Api.Features.Auth.AuthResponse>();
        Assert.Equal(24, body!.User.Profile.ZikrSize);
        Assert.Equal(onboarded, body.User.Profile.OnboardedAt);
    }
}
