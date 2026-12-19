using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RegalElfajr.Api.Data;
using RegalElfajr.Api.Domain;
using RegalElfajr.Api.Features.Security;

namespace RegalElfajr.Api.Features.Auth;

/// <summary>Account lifecycle: register, login, password changes, recovery code, delete. Cookie issuing stays here too.</summary>
public sealed class AccountService(
    UserManager<AppUser> users,
    SignInManager<AppUser> signIn,
    IPasswordHasher<AppUser> hasher,
    AppDbContext db,
    TimeProvider time,
    RecoveryAttemptLimiter recoveryLimiter)
{
    public const string SuperAdminRole = AppRoles.SuperAdmin;
    private static readonly TimeSpan LastSeenEvery = TimeSpan.FromHours(1);

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    public async Task<AuthResult<AuthResponse>> RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        var profile = request.Profile;
        if (!ProfileRules.IsValid(profile)) return new AuthFailure(AuthCodes.InvalidInput);

        var email = NormalizeEmail(request.Email);
        var now = time.GetUtcNow();
        var code = RecoveryCodes.Generate();
        var user = new AppUser
        {
            UserName = email,
            Email = email,
            DisplayName = ProfileRules.CleanName(profile.DisplayName)!,
            AvatarKey = profile.AvatarKey,
            Governorate = profile.Governorate,
            ShowOnLeaderboard = profile.ShowOnLeaderboard!.Value,
            AllowEncouragement = profile.AllowEncouragement ?? true,
            Theme = profile.Theme ?? AppUser.DefaultTheme,
            ZikrSize = profile.ZikrSize ?? AppUser.DefaultZikrSize,
            OnboardedAt = profile.OnboardedAt ?? now,
            CreatedAt = now,
            LastSeenAt = now,
            SettingsUpdatedAt = now,
        };
        user.RecoveryCodeHash = RecoveryCodes.Hash(hasher, user, code);

        var created = await users.CreateAsync(user, request.Password);
        if (!created.Succeeded)
        {
            if (created.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName")) return new AuthFailure(AuthCodes.EmailTaken);
            return new AuthFailure(created.Errors.Any(e => e.Code.StartsWith("Password", StringComparison.Ordinal))
                ? AuthCodes.WeakPassword : AuthCodes.InvalidInput);
        }

        db.UserHabits.AddRange(profile.EnabledHabits.Select(key => new UserHabit
        {
            UserId = user.Id,
            HabitKey = key,
            Enabled = true,
            DailyTarget = key == HabitKeys.Quran ? profile.QuranGoal : null,
        }));
        await db.SaveChangesAsync(ct);

        await signIn.SignInAsync(user, isPersistent: true);
        return new AuthResponse { User = await ToAccountAsync(user, ct), RecoveryCode = code };
    }

    public async Task<AuthResult<AccountDto>> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(NormalizeEmail(request.Email));
        if (user is null)
        {
            // Same work and same answer as a wrong password, so timing and body do not reveal which emails exist.
            hasher.HashPassword(new AppUser(), request.Password);
            return new AuthFailure(AuthCodes.InvalidCredentials);
        }

        var result = await signIn.PasswordSignInAsync(user, request.Password, isPersistent: true, lockoutOnFailure: true);
        if (result.IsLockedOut) return await LockedAsync(user);
        if (!result.Succeeded) return new AuthFailure(AuthCodes.InvalidCredentials);
        await TouchAsync(user, ct);
        return await ToAccountAsync(user, ct);
    }

    public async Task<AccountDto?> CurrentAsync(Guid userId, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null) return null;
        await TouchAsync(user, ct);
        return await ToAccountAsync(user, ct);
    }

    public Task SignOutAsync() => signIn.SignOutAsync();

    public async Task<AuthFailure?> ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null) return new AuthFailure(AuthCodes.InvalidCredentials);
        if (await CheckPasswordAsync(user, request.CurrentPassword) is { } failure) return failure;

        var changed = await users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!changed.Succeeded) return new AuthFailure(AuthCodes.WeakPassword);
        user.MustChangePassword = false;
        await users.UpdateAsync(user);
        await signIn.RefreshSignInAsync(user);
        return null;
    }

    public async Task<AuthResult<AuthResponse>> RecoverAsync(RecoverRequest request, IPAddress? ip, CancellationToken ct)
    {
        var email = NormalizeEmail(request.Email);
        var check = recoveryLimiter.Check(email, ip);
        if (!check.Allowed) return new AuthFailure(AuthCodes.RateLimited, check.RetryAfter);

        var user = await users.FindByEmailAsync(email);
        var valid = RecoveryCodes.Verify(hasher, user ?? new AppUser(), user?.RecoveryCodeHash, request.RecoveryCode);
        if (user is null || !valid)
        {
            recoveryLimiter.RecordFailure(email, ip);
            return new AuthFailure(AuthCodes.InvalidRecovery);
        }

        var token = await users.GeneratePasswordResetTokenAsync(user);
        var reset = await users.ResetPasswordAsync(user, token, request.NewPassword);
        if (!reset.Succeeded) return new AuthFailure(AuthCodes.WeakPassword);

        var code = RecoveryCodes.Generate();
        user.RecoveryCodeHash = RecoveryCodes.Hash(hasher, user, code);
        user.MustChangePassword = false;
        await users.UpdateAsync(user);
        await users.SetLockoutEndDateAsync(user, null);
        await users.ResetAccessFailedCountAsync(user);
        await users.UpdateSecurityStampAsync(user);
        recoveryLimiter.RecordSuccess(email, ip);

        await signIn.SignInAsync(user, isPersistent: true);
        return new AuthResponse { User = await ToAccountAsync(user, ct), RecoveryCode = code };
    }

    public async Task<AuthResult<RecoveryCodeResponse>> NewRecoveryCodeAsync(Guid userId, string password, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null) return new AuthFailure(AuthCodes.InvalidCredentials);
        if (await CheckPasswordAsync(user, password) is { } failure) return failure;

        var code = RecoveryCodes.Generate();
        user.RecoveryCodeHash = RecoveryCodes.Hash(hasher, user, code);
        await users.UpdateAsync(user);
        return new RecoveryCodeResponse { RecoveryCode = code };
    }

    public async Task<AuthFailure?> DeleteAsync(Guid userId, string password, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null) return new AuthFailure(AuthCodes.InvalidCredentials);
        if (await users.IsInRoleAsync(user, SuperAdminRole)) return new AuthFailure(AuthCodes.SuperAdmin);
        if (await CheckPasswordAsync(user, password) is { } failure) return failure;

        // Logs and habits are removed explicitly (not relying on a cascade the provider may lack); push rows keep their device (FK SET NULL).
        await db.DailyLogs.Where(l => l.UserId == userId).ExecuteDeleteAsync(ct);
        await db.UserHabits.Where(h => h.UserId == userId).ExecuteDeleteAsync(ct);
        // Second cascade paths are NoAction in the model (SQL Server), so clean up by hand.
        await db.MessageReads.Where(r => r.UserId == userId).ExecuteDeleteAsync(ct);
        await db.EncouragementLogs.Where(l => l.SenderId == userId || l.RecipientId == userId).ExecuteDeleteAsync(ct);
        await db.GroupReports.Where(r => r.ReporterUserId == userId).ExecuteDeleteAsync(ct);
        await db.GroupReports.Where(r => r.ResolvedById == userId).ExecuteUpdateAsync(s => s.SetProperty(r => r.ResolvedById, (Guid?)null), ct);
        await db.GroupInactiveEncourageLogs.Where(b => b.TriggeredById == userId).ExecuteUpdateAsync(s => s.SetProperty(b => b.TriggeredById, (Guid?)null), ct);
        await db.GroupMembers.Where(m => m.UserId == userId).ExecuteDeleteAsync(ct);
        await db.GroupAdmins.Where(a => a.UserId == userId).ExecuteDeleteAsync(ct);
        await db.Messages.Where(m => m.CreatedById == userId).ExecuteUpdateAsync(s => s.SetProperty(m => m.CreatedById, (Guid?)null), ct);
        await db.Groups.Where(g => g.CreatedById == userId).ExecuteUpdateAsync(s => s.SetProperty(g => g.CreatedById, (Guid?)null), ct);
        var deleted = await users.DeleteAsync(user);
        if (!deleted.Succeeded) return new AuthFailure(AuthCodes.InvalidInput);
        await signIn.SignOutAsync();
        return null;
    }

    /// <summary>Admin reset (SuperAdmin only in M2): a temporary password the user must change at next sign-in.</summary>
    public async Task<AuthResult<TemporaryPasswordResponse>> AdminResetPasswordAsync(Guid targetId, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(targetId.ToString());
        if (user is null) return new AuthFailure(AuthCodes.InvalidInput);

        var temporary = RecoveryCodes.TemporaryPassword();
        var token = await users.GeneratePasswordResetTokenAsync(user);
        var reset = await users.ResetPasswordAsync(user, token, temporary);
        if (!reset.Succeeded) return new AuthFailure(AuthCodes.WeakPassword);
        user.MustChangePassword = true;
        await users.UpdateAsync(user);
        await users.SetLockoutEndDateAsync(user, null);
        await users.ResetAccessFailedCountAsync(user);
        await users.UpdateSecurityStampAsync(user);
        return new TemporaryPasswordResponse { TemporaryPassword = temporary };
    }

    /// <summary>Creates an account for someone who has none (a new admin): temporary password, must change it at first sign-in.</summary>
    public async Task<AuthResult<(AppUser User, string TemporaryPassword)>> AdminCreateAsync(string email, string displayName, CancellationToken ct)
    {
        var name = ProfileRules.CleanName(displayName);
        if (name is null) return new AuthFailure(AuthCodes.InvalidInput);
        var now = time.GetUtcNow();
        var temporary = RecoveryCodes.TemporaryPassword();
        var user = new AppUser
        {
            UserName = NormalizeEmail(email), Email = NormalizeEmail(email), DisplayName = name, AvatarKey = AvatarKeys.All[0],
            ShowOnLeaderboard = false, MustChangePassword = true, CreatedAt = now, LastSeenAt = now, SettingsUpdatedAt = now,
        };
        var created = await users.CreateAsync(user, temporary);
        if (!created.Succeeded) return new AuthFailure(created.Errors.Any(e => e.Code.StartsWith("Duplicate", StringComparison.Ordinal)) ? AuthCodes.EmailTaken : AuthCodes.InvalidInput);
        return (user, temporary);
    }

    /// <summary>Checks the password with lockout counting. Null when it is right.</summary>
    private async Task<AuthFailure?> CheckPasswordAsync(AppUser user, string password)
    {
        var result = await signIn.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
        if (result.IsLockedOut) return (await LockedAsync(user)).Failure;
        return result.Succeeded ? null : new AuthFailure(AuthCodes.WrongPassword);
    }

    private async Task<AuthResult<AccountDto>> LockedAsync(AppUser user)
    {
        var end = await users.GetLockoutEndDateAsync(user);
        var wait = end is null ? TimeSpan.FromMinutes(15) : end.Value - time.GetUtcNow();
        return new AuthFailure(AuthCodes.LockedOut, wait > TimeSpan.Zero ? wait : TimeSpan.FromMinutes(1));
    }

    private async Task TouchAsync(AppUser user, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        if (now - user.LastSeenAt < LastSeenEvery) return;
        await db.Users.Where(u => u.Id == user.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.LastSeenAt, now), ct);
        user.LastSeenAt = now;
    }

    public async Task<AccountDto> ToAccountAsync(AppUser user, CancellationToken ct)
    {
        var habits = await db.UserHabits.AsNoTracking().Where(h => h.UserId == user.Id && h.Enabled).ToListAsync(ct);
        return new AccountDto
        {
            Id = user.Id,
            Email = user.Email ?? string.Empty,
            Roles = [.. await users.GetRolesAsync(user)],
            MustChangePassword = user.MustChangePassword,
            Profile = ProfileMapper.ToDto(user, habits),
        };
    }
}
