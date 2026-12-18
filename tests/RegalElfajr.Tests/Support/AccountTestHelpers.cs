using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Auth;
using RegalElfajr.Api.Features.Logs;

namespace RegalElfajr.Tests.Support;

public static class AccountTestHelpers
{
    public const string Password = "fajr2026";

    public static object Profile(bool? showOnLeaderboard = true, string avatar = "av1", string name = "أحمد",
        string[]? habits = null, int quranGoal = 5, string? governorate = "cairo", string? theme = null) => new
        {
            displayName = name,
            avatarKey = avatar,
            governorate,
            enabledHabits = habits ?? ["fajr", "dhuhr", "quran"],
            quranGoal,
            showOnLeaderboard,
            theme,
        };

    public static Task<HttpResponseMessage> PostRegister(this HttpClient client, string email, string password = Password, object? profile = null) =>
        client.PostAsJsonAsync("/api/auth/register", new { email, password, profile = profile ?? Profile() });

    /// <summary>Registers and returns the parsed response (201 expected).</summary>
    public static async Task<AuthResponse> RegisterAsync(this HttpClient client, string email, string password = Password, bool showOnLeaderboard = true)
    {
        var response = await client.PostRegister(email, password, Profile(showOnLeaderboard));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    public static Task<HttpResponseMessage> PostLogin(this HttpClient client, string email, string password = Password) =>
        client.PostAsJsonAsync("/api/auth/login", new { email, password });

    public static async Task<SyncResponse> SyncAsync(this HttpClient client, object request)
    {
        var response = await client.PostAsJsonAsync("/api/sync", request);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<SyncResponse>())!;
    }

    public static async Task<List<DailyLog>> LogsOf(ApiFactory factory, Guid userId)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().DailyLogs.AsNoTracking()
            .Where(l => l.UserId == userId).OrderBy(l => l.Date).ThenBy(l => l.HabitKey).ToListAsync();
    }
}
