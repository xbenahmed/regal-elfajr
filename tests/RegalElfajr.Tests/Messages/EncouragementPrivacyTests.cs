using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Admin;
using RegalElfajr.Api.Features.Auth;
using RegalElfajr.Api.Features.Messages;
using RegalElfajr.Api.Features.Rankings;
using RegalElfajr.Tests.Support;
using static RegalElfajr.Tests.Support.AccountTestHelpers;

namespace RegalElfajr.Tests.Messages;

public sealed class EncouragementPrivacyTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 18, 10, 0, 0, TimeSpan.Zero);

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static ApiFactory CreateFactory(TimeProvider? time = null)
    {
        var f = new ApiFactory(time: time ?? new FixedTime(FixedNow));
        f.EnsureDatabase();
        return f;
    }

    private static async Task<string> CodeOf(HttpResponseMessage r)
    {
        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("code").GetString()!;
    }

    private static async Task<Guid> CreateUserAsync(ApiFactory f, string email, string name, bool allowEncouragement = true, bool showOnBoard = true, string? role = null)
    {
        using var scope = f.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        if (role is not null && !await roles.RoleExistsAsync(role))
            await roles.CreateAsync(new IdentityRole<Guid>(role));

        var user = new AppUser
        {
            UserName = email,
            Email = email,
            DisplayName = name,
            AvatarKey = "av1",
            ShowOnLeaderboard = showOnBoard,
            AllowEncouragement = allowEncouragement,
            CreatedAt = FixedNow.AddDays(-20),
            LastSeenAt = FixedNow,
            SettingsUpdatedAt = FixedNow,
        };
        Assert.True((await users.CreateAsync(user, "pass-123456")).Succeeded);
        if (role is not null) Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
        return user.Id;
    }

    private static async Task<HttpClient> LoginAsync(ApiFactory f, string email)
    {
        var c = f.CreateApiClient();
        Assert.Equal(HttpStatusCode.OK, (await c.PostLogin(email, "pass-123456")).StatusCode);
        return c;
    }

    private static async Task<Guid> SeedGroupAsync(ApiFactory f, string name, string code, Guid[] members, Guid[] admins, DateOnly? joinedOn = null)
    {
        using var scope = f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var g = new Group
        {
            Id = Guid.NewGuid(),
            Name = name,
            Kind = GroupKind.Friends,
            InviteCode = code,
            CongratsTopN = 10,
            IsActive = true,
            CreatedAt = FixedNow.AddDays(-20),
        };
        db.Groups.Add(g);
        var j = joinedOn ?? DateOnly.FromDateTime(FixedNow.UtcDateTime).AddDays(-10);
        foreach (var m in members) db.GroupMembers.Add(new GroupMember { GroupId = g.Id, UserId = m, JoinedAt = FixedNow.AddDays(-10), JoinedOn = j });
        foreach (var a in admins) db.GroupAdmins.Add(new GroupAdmin { GroupId = g.Id, UserId = a });
        await db.SaveChangesAsync();
        return g.Id;
    }

    private static async Task SeedFajrMosqueAsync(ApiFactory f, Guid userId, DateOnly date)
    {
        using var scope = f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.DailyLogs.Add(new DailyLog
        {
            UserId = userId,
            Date = date,
            HabitKey = HabitKeys.Fajr,
            Value = 2,
            UpdatedAt = FixedNow,
            Version = 1,
        });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Five_exact_templates_are_seeded_and_non_super_admins_cannot_send_free_text()
    {
        using var f = CreateFactory();
        var superId = await CreateUserAsync(f, "super@ex.com", "سري للغاية", role: AppRoles.SuperAdmin);
        var adminId = await CreateUserAsync(f, "admin@ex.com", "مشرف", role: AppRoles.Admin);
        var memberId = await CreateUserAsync(f, "member@ex.com", "عضو");
        var gid = await SeedGroupAsync(f, "مجموعة النور", "NOOR-22222", [adminId, memberId], [adminId]);

        using var super = await LoginAsync(f, "super@ex.com");
        using var admin = await LoginAsync(f, "admin@ex.com");
        using var member = await LoginAsync(f, "member@ex.com");

        // Exact 5 seeded phrases
        var templates = await member.GetFromJsonAsync<List<EncouragementTemplateDto>>("/api/encouragement/templates");
        Assert.NotNull(templates);
        Assert.Equal(5, templates.Count);
        Assert.Contains(templates, t => t.Text == "شِد حيلك يا بطل" && t.Category == "encourage");
        Assert.Contains(templates, t => t.Text == "ربنا يثبّتك" && t.Category == "encourage");
        Assert.Contains(templates, t => t.Text == "تقبّل الله" && t.Category == "after_prayer");
        Assert.Contains(templates, t => t.Text == "إنت فين؟ مختفي ليه؟" && t.Category == "inactive");
        Assert.Contains(templates, t => t.Text == "جزاك الله خيرًا" && t.Category == "general");

        // Group admin & member cannot send or read free-text admin messages
        var msgBody = new { target = "group", groupId = gid, kind = "admin", body = "رسالة حرة" };
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsJsonAsync("/api/admin/messages", msgBody)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/admin/messages")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PostAsJsonAsync("/api/admin/messages", msgBody)).StatusCode);

        // Group admin cannot access member lists, reports, inactive list, or reset-password
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/admin/users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync($"/api/admin/users/{memberId}/report")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/admin/inactive")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsync($"/api/admin/users/{memberId}/reset-password", null)).StatusCode);

        // SuperAdmin message shows strictly «رجال الفجر» and never leaks SuperAdmin name/email/role
        var sent = await super.PostAsJsonAsync("/api/admin/messages", new { target = "all", kind = "admin", body = "تنبيه عام" });
        Assert.Equal(HttpStatusCode.Created, sent.StatusCode);

        var inboxRaw = await (await member.GetAsync("/api/messages")).Content.ReadAsStringAsync();
        Assert.Contains("رجال الفجر", inboxRaw);
        Assert.DoesNotContain("سري للغاية", inboxRaw);
        Assert.DoesNotContain("super@ex.com", inboxRaw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("superadmin", inboxRaw, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(superId.ToString(), inboxRaw, StringComparison.OrdinalIgnoreCase);

        // AdminMeDto never leaks "SuperAdmin" string to group admin
        var meRaw = await (await admin.GetAsync("/api/admin/me")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("superadmin", meRaw, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("capabilities", meRaw);

        // Members never see group admin names in /groups/mine or /groups/preview
        var mine = await member.GetFromJsonAsync<JsonElement>("/api/groups/mine");
        Assert.Empty(mine.GetProperty("items")[0].GetProperty("admins").EnumerateArray());
        var preview = await member.GetFromJsonAsync<JsonElement>("/api/groups/preview?code=NOOR-22222");
        Assert.Empty(preview.GetProperty("admins").EnumerateArray());
    }

    [Fact]
    public async Task Recipient_token_is_scoped_to_group_and_month_and_phrases_enforce_limits_and_opt_out()
    {
        using var f = CreateFactory();
        var today = DateOnly.FromDateTime(FixedNow.UtcDateTime);
        var senderId = await CreateUserAsync(f, "s@ex.com", "المرسل");
        var r1 = await CreateUserAsync(f, "r1@ex.com", "الأول");
        var rOff = await CreateUserAsync(f, "off@ex.com", "المغلق", allowEncouragement: false);

        var g1 = await SeedGroupAsync(f, "مجموعة ١", "GRP1-22222", [senderId, r1, rOff], []);
        var g2 = await SeedGroupAsync(f, "مجموعة ٢", "GRP2-22222", [senderId, r1], []);

        await SeedFajrMosqueAsync(f, senderId, today);
        await SeedFajrMosqueAsync(f, r1, today);
        await SeedFajrMosqueAsync(f, rOff, today);

        using var sender = await LoginAsync(f, "s@ex.com");
        using var receiver = await LoginAsync(f, "r1@ex.com");

        // Global board never emits recipientToken
        var globalJson = await (await sender.GetAsync("/api/leaderboard")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("recipientToken", globalJson);

        // Group 1 board gives opaque recipientToken for others, null for self
        var board1 = await sender.GetFromJsonAsync<LeaderboardDto>($"/api/groups/{g1}/leaderboard");
        Assert.NotNull(board1);
        Assert.Null(board1.Items.Single(i => i.IsMe).RecipientToken);
        var r1Item = board1.Items.Single(i => i.DisplayName == "الأول");
        var rOffItem = board1.Items.Single(i => i.DisplayName == "المغلق");
        Assert.False(string.IsNullOrEmpty(r1Item.RecipientToken));

        // Token from group 1 cannot be reused on group 2
        var crossGroup = await sender.PostAsJsonAsync($"/api/groups/{g2}/encourage", new { recipientToken = r1Item.RecipientToken, templateId = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, crossGroup.StatusCode);
        Assert.Equal(AuthCodes.InvalidRecipientToken, await CodeOf(crossGroup));

        // Token from group 1 and group 2 for same user are distinct (cannot be linked)
        var board2 = await sender.GetFromJsonAsync<LeaderboardDto>($"/api/groups/{g2}/leaderboard");
        var r1ItemG2 = board2!.Items.Single(i => i.DisplayName == "الأول");
        Assert.NotEqual(r1Item.RecipientToken, r1ItemG2.RecipientToken);

        // Token bound to another month is rejected
        using (var scope = f.Services.CreateScope())
        {
            var tokenSvc = scope.ServiceProvider.GetRequiredService<RecipientTokenService>();
            var wrongMonthToken = tokenSvc.Protect(g1, 1440, 1, r1);
            var badMonth = await sender.PostAsJsonAsync($"/api/groups/{g1}/encourage", new { recipientToken = wrongMonthToken, templateId = 1 });
            Assert.Equal(HttpStatusCode.BadRequest, badMonth.StatusCode);
            Assert.Equal(AuthCodes.InvalidRecipientToken, await CodeOf(badMonth));
        }

        // Valid phrase succeeds and recipient sees anonymous message
        var ok = await sender.PostAsJsonAsync($"/api/groups/{g1}/encourage", new { recipientToken = r1Item.RecipientToken, templateId = 1 });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var inbox = await receiver.GetFromJsonAsync<InboxResponse>("/api/messages");
        Assert.NotNull(inbox);
        var msg = Assert.Single(inbox.Items);
        Assert.Null(msg.FromName);
        Assert.Equal("وصلك تشجيع من صديق في مجموعتك: شِد حيلك يا بطل", msg.Body);

        // 2nd phrase to same pair same day rejected (even via group 2!)
        var dup = await sender.PostAsJsonAsync($"/api/groups/{g2}/encourage", new { recipientToken = r1ItemG2.RecipientToken, templateId = 2 });
        Assert.Equal(HttpStatusCode.TooManyRequests, dup.StatusCode);
        Assert.Equal(AuthCodes.EncouragementPairLimit, await CodeOf(dup));

        // Opt-out recipient rejected
        var optOut = await sender.PostAsJsonAsync($"/api/groups/{g1}/encourage", new { recipientToken = rOffItem.RecipientToken, templateId = 1 });
        Assert.Equal(HttpStatusCode.Conflict, optOut.StatusCode);
        Assert.Equal(AuthCodes.EncouragementDisabled, await CodeOf(optOut));

        // 10/day sender cap enforced (already sent 1 to r1; send 9 more to 9 distinct members, 11th rejected)
        for (var i = 0; i < 10; i++)
        {
            var extraId = await CreateUserAsync(f, $"e{i}@ex.com", $"عضو {i}");
            using var scope = f.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.GroupMembers.Add(new GroupMember { GroupId = g1, UserId = extraId, JoinedAt = FixedNow.AddDays(-5), JoinedOn = today.AddDays(-5) });
            await db.SaveChangesAsync();
            var tok = scope.ServiceProvider.GetRequiredService<RecipientTokenService>();
            var cal = scope.ServiceProvider.GetRequiredService<RankingCalendar>();
            var cur = await cal.CurrentAsync();
            var token = tok.Protect(g1, cur.Year, cur.Month, extraId);

            var res = await sender.PostAsJsonAsync($"/api/groups/{g1}/encourage", new { recipientToken = token, templateId = 3 });
            if (i < 9) Assert.Equal(HttpStatusCode.OK, res.StatusCode);
            else
            {
                Assert.Equal(HttpStatusCode.TooManyRequests, res.StatusCode);
                Assert.Equal(AuthCodes.EncouragementDailyLimit, await CodeOf(res));
            }
        }
    }

    [Fact]
    public async Task Encourage_inactive_runs_once_per_day_per_group_and_returns_count_only()
    {
        using var f = CreateFactory();
        var adminId = await CreateUserAsync(f, "adm@ex.com", "مشرف", role: AppRoles.Admin);
        var inactive1 = await CreateUserAsync(f, "in1@ex.com", "غائب ١");
        var inactiveOff = await CreateUserAsync(f, "inoff@ex.com", "غائب مغلق", allowEncouragement: false);
        var gid = await SeedGroupAsync(f, "مجموعة الفجر", "FAJR-22222", [adminId, inactive1, inactiveOff], [adminId]);

        using var admin = await LoginAsync(f, "adm@ex.com");
        var first = await admin.PostAsJsonAsync($"/api/admin/groups/{gid}/encourage-inactive", new { templateId = 4, days = 3 });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var raw = await first.Content.ReadAsStringAsync();
        Assert.DoesNotContain("غائب", raw);
        Assert.DoesNotContain(inactive1.ToString(), raw);
        using var doc = JsonDocument.Parse(raw);
        Assert.Equal(1, doc.RootElement.GetProperty("sent").GetInt32());

        // 2nd call same day rejected
        var second = await admin.PostAsJsonAsync($"/api/admin/groups/{gid}/encourage-inactive", new { templateId = 4, days = 3 });
        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
        Assert.Equal(AuthCodes.InactiveEncourageDailyLimit, await CodeOf(second));
    }

    [Fact]
    public async Task Group_reports_enforce_dedupe_and_five_per_day_and_super_admin_disables_in_one_click()
    {
        using var f = CreateFactory();
        await CreateUserAsync(f, "super@ex.com", "إدارة", role: AppRoles.SuperAdmin);
        var userId = await CreateUserAsync(f, "u@ex.com", "مستخدم");
        var gids = new List<Guid>();
        for (var i = 0; i < 6; i++)
            gids.Add(await SeedGroupAsync(f, $"مجموعة {i}", $"GRP{i}-22222", [userId], []));

        using var user = await LoginAsync(f, "u@ex.com");
        using var super = await LoginAsync(f, "super@ex.com");

        // Non-SuperAdmin cannot read reports
        Assert.Equal(HttpStatusCode.Forbidden, (await user.GetAsync("/api/admin/group-reports")).StatusCode);

        // First report + duplicate report (deduped, does not count twice toward daily limit)
        var r0 = await user.PostAsJsonAsync($"/api/groups/{gids[0]}/report", new { reason = "inappropriate_name", note = "اسم غير مناسب" });
        Assert.Equal(HttpStatusCode.Created, r0.StatusCode);
        var dup = await user.PostAsJsonAsync($"/api/groups/{gids[0]}/report", new { reason = "spam" });
        Assert.Equal(HttpStatusCode.OK, dup.StatusCode);

        // 4 more distinct groups succeed (total 5/day)
        for (var i = 1; i < 5; i++)
            Assert.Equal(HttpStatusCode.Created, (await user.PostAsJsonAsync($"/api/groups/{gids[i]}/report", new { reason = "spam" })).StatusCode);

        // 6th distinct group same day rejected (max 5/user/day)
        var sixth = await user.PostAsJsonAsync($"/api/groups/{gids[5]}/report", new { reason = "spam" });
        Assert.Equal(HttpStatusCode.TooManyRequests, sixth.StatusCode);
        Assert.Equal(AuthCodes.ReportDailyLimit, await CodeOf(sixth));

        // SuperAdmin disables reported group in one click
        var list = await super.GetFromJsonAsync<List<GroupReportDto>>("/api/admin/group-reports");
        Assert.NotNull(list);
        Assert.Equal(5, list.Count);
        var disable = await super.PostAsync($"/api/admin/group-reports/{list[0].Id}/disable-group", null);
        Assert.Equal(HttpStatusCode.OK, disable.StatusCode);
    }

    [Fact]
    public async Task SuperAdmin_can_manage_templates_and_disable_rejects_further_use()
    {
        using var f = CreateFactory();
        await CreateUserAsync(f, "super@ex.com", "إدارة", role: AppRoles.SuperAdmin);
        var u = await CreateUserAsync(f, "u@ex.com", "عضو");
        using var super = await LoginAsync(f, "super@ex.com");
        using var member = await LoginAsync(f, "u@ex.com");

        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync("/api/admin/templates")).StatusCode);
        var created = await super.PostAsJsonAsync("/api/admin/templates", new { category = "general", text = "بارك الله فيك", isActive = true, sortOrder = 10 });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var dto = await created.Content.ReadFromJsonAsync<EncouragementTemplateDto>();
        Assert.NotNull(dto);

        Assert.Equal(HttpStatusCode.NoContent, (await super.DeleteAsync($"/api/admin/templates/{dto.Id}")).StatusCode);
        var active = await member.GetFromJsonAsync<List<EncouragementTemplateDto>>("/api/encouragement/templates");
        Assert.DoesNotContain(active!, t => t.Id == dto.Id);
    }
}
