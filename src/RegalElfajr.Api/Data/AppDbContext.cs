using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using RegalElfajr.Api.Domain;

namespace RegalElfajr.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options), IDataProtectionKeyContext
{
    public DbSet<PushSubscription> PushSubscriptions => Set<PushSubscription>();
    public DbSet<PushSendLog> PushSendLogs => Set<PushSendLog>();
    public DbSet<DailyLog> DailyLogs => Set<DailyLog>();
    public DbSet<UserHabit> UserHabits => Set<UserHabit>();
    public DbSet<Group> Groups => Set<Group>();
    public DbSet<GroupMember> GroupMembers => Set<GroupMember>();
    public DbSet<GroupAdmin> GroupAdmins => Set<GroupAdmin>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<MessageRead> MessageReads => Set<MessageRead>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();
    public DbSet<RankingMonth> RankingMonths => Set<RankingMonth>();
    public DbSet<MonthlyRanking> MonthlyRankings => Set<MonthlyRanking>();
    public DbSet<MonthlyUserStat> MonthlyUserStats => Set<MonthlyUserStat>();
    public DbSet<EncouragementTemplate> EncouragementTemplates => Set<EncouragementTemplate>();
    public DbSet<EncouragementLog> EncouragementLogs => Set<EncouragementLog>();
    public DbSet<GroupInactiveEncourageLog> GroupInactiveEncourageLogs => Set<GroupInactiveEncourageLog>();
    public DbSet<GroupReport> GroupReports => Set<GroupReport>();

    /// <summary>Cookie-signing keys, kept in the database so a deploy or restart does not log everyone out.</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<AppUser>(user =>
        {
            user.Property(u => u.DisplayName).HasMaxLength(AppUser.DisplayNameMaxLength).IsRequired();
            user.Property(u => u.AvatarKey).HasMaxLength(32);
            user.Property(u => u.AvatarUrl).HasMaxLength(512);
            user.Property(u => u.Governorate).HasMaxLength(64);
            user.Property(u => u.AllowEncouragement).HasDefaultValue(true).IsRequired();
            user.Property(u => u.Theme).HasMaxLength(16).HasDefaultValue(AppUser.DefaultTheme).IsRequired();
            user.Property(u => u.ZikrSize).HasDefaultValue(AppUser.DefaultZikrSize).IsRequired();
            user.Property(u => u.RecoveryCodeHash).HasMaxLength(256);
        });

        builder.Entity<PushSubscription>(sub =>
        {
            sub.HasKey(s => s.Id);
            sub.Property(s => s.Endpoint).HasMaxLength(2048).IsUnicode(false).IsRequired();
            sub.Property(s => s.EndpointHash).HasColumnType("binary(32)").IsRequired();
            sub.HasIndex(s => s.EndpointHash).IsUnique();
            sub.Property(s => s.P256dh).HasMaxLength(128).IsUnicode(false).IsRequired();
            sub.Property(s => s.Auth).HasMaxLength(64).IsUnicode(false).IsRequired();
            sub.Property(s => s.Governorate).HasMaxLength(64).IsUnicode(false).IsRequired();
            sub.Property(s => s.TimeZone).HasMaxLength(64).IsUnicode(false).IsRequired();
            sub.Property(s => s.Digits).HasMaxLength(4).IsUnicode(false).IsRequired();
            sub.Property(s => s.Paused).HasDefaultValue(false).IsRequired();
            sub.Property(s => s.DeviceHint).HasMaxLength(48);
            sub.Property(s => s.LastSendStatus).HasMaxLength(32).IsUnicode(false);
            // Deleting an account keeps the anonymous reminder working on the device.
            sub.HasOne<AppUser>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.SetNull);
            sub.HasIndex(s => s.UserId);
        });

        builder.Entity<PushSendLog>(log =>
        {
            log.HasKey(l => new { l.SubscriptionId, l.PrayerKey, l.CairoDate });
            log.Property(l => l.PrayerKey).HasMaxLength(16).IsUnicode(false);
            log.Property(l => l.Error).HasMaxLength(120);
            log.HasIndex(l => l.CairoDate);
            log.HasOne<PushSubscription>().WithMany().HasForeignKey(l => l.SubscriptionId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<DailyLog>(log =>
        {
            log.HasKey(l => l.Id);
            log.Property(l => l.HabitKey).HasMaxLength(16).IsUnicode(false).IsRequired();
            log.HasIndex(l => new { l.UserId, l.Date, l.HabitKey }).IsUnique();
            log.HasIndex(l => new { l.UserId, l.Version });
            // Filtered narrow index for mosque-Fajr lookback/streak queries (12.8x smaller than full Date INCLUDE index).
            log.HasIndex(l => l.Date)
                .HasDatabaseName("IX_DailyLogs_Date_FajrMosque")
                .HasFilter("[HabitKey] = 'fajr' AND [Value] = 2")
                .IncludeProperties(l => l.UserId);
            log.HasOne<AppUser>().WithMany().HasForeignKey(l => l.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<UserHabit>(habit =>
        {
            habit.HasKey(h => new { h.UserId, h.HabitKey });
            habit.Property(h => h.HabitKey).HasMaxLength(16).IsUnicode(false);
            habit.HasOne<AppUser>().WithMany().HasForeignKey(h => h.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        // SQL Server allows one cascade path per table pair, and SQLite tests do not catch violations:
        // the second path to AppUser is NoAction and AccountService.DeleteAsync cleans up explicitly.
        builder.Entity<Group>(group =>
        {
            group.HasKey(g => g.Id);
            group.Property(g => g.Name).HasMaxLength(60).IsRequired();
            group.Property(g => g.Kind).HasConversion<string>().HasMaxLength(16).IsUnicode(false);
            group.Property(g => g.Place).HasMaxLength(80);
            group.Property(g => g.InviteCode).HasMaxLength(16).IsUnicode(false).IsRequired();
            group.HasIndex(g => g.InviteCode).IsUnique();
            group.HasOne<AppUser>().WithMany().HasForeignKey(g => g.CreatedById).OnDelete(DeleteBehavior.NoAction);
        });

        builder.Entity<GroupMember>(member =>
        {
            member.HasKey(m => new { m.GroupId, m.UserId });
            member.HasIndex(m => m.UserId);
            member.HasOne<Group>().WithMany().HasForeignKey(m => m.GroupId).OnDelete(DeleteBehavior.Cascade);
            member.HasOne<AppUser>().WithMany().HasForeignKey(m => m.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<GroupAdmin>(admin =>
        {
            admin.HasKey(a => new { a.GroupId, a.UserId });
            admin.HasIndex(a => a.UserId);
            admin.HasOne<Group>().WithMany().HasForeignKey(a => a.GroupId).OnDelete(DeleteBehavior.Cascade);
            admin.HasOne<AppUser>().WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Message>(message =>
        {
            message.HasKey(m => m.Id);
            message.Property(m => m.Kind).HasConversion<string>().HasMaxLength(16).IsUnicode(false);
            message.Property(m => m.Title).HasMaxLength(80);
            message.Property(m => m.Body).HasMaxLength(500).IsRequired();
            message.HasIndex(m => new { m.ToUserId, m.Id });
            message.HasIndex(m => new { m.GroupId, m.Id });
            message.HasOne<AppUser>().WithMany().HasForeignKey(m => m.ToUserId).OnDelete(DeleteBehavior.Cascade);
            message.HasOne<Group>().WithMany().HasForeignKey(m => m.GroupId).OnDelete(DeleteBehavior.Cascade);
            message.HasOne<AppUser>().WithMany().HasForeignKey(m => m.CreatedById).OnDelete(DeleteBehavior.NoAction);
        });

        builder.Entity<MessageRead>(read =>
        {
            read.HasKey(r => new { r.MessageId, r.UserId });
            read.HasIndex(r => r.UserId);
            read.HasOne<Message>().WithMany().HasForeignKey(r => r.MessageId).OnDelete(DeleteBehavior.Cascade);
            read.HasOne<AppUser>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.NoAction);
        });

        builder.Entity<AppSetting>(setting =>
        {
            setting.HasKey(s => s.Key);
            setting.Property(s => s.Key).HasMaxLength(64).IsUnicode(false);
            setting.Property(s => s.Value).HasMaxLength(256).IsRequired();
        });

        builder.Entity<RankingMonth>(month =>
        {
            month.HasKey(m => new { m.HijriYear, m.HijriMonth });
        });

        builder.Entity<MonthlyRanking>(ranking =>
        {
            ranking.HasKey(r => r.Id);
            // Unfiltered unique index so SQL Server prevents duplicate global rows (GroupId IS NULL).
            ranking.HasIndex(r => new { r.HijriYear, r.HijriMonth, r.GroupId, r.UserId }).IsUnique().HasFilter(null);
            ranking.HasIndex(r => new { r.HijriYear, r.HijriMonth, r.GroupId, r.Rank });
            ranking.HasIndex(r => r.UserId);
            ranking.HasOne<AppUser>().WithMany().HasForeignKey(r => r.UserId).OnDelete(DeleteBehavior.Cascade);
            ranking.HasOne<Group>().WithMany().HasForeignKey(r => r.GroupId).OnDelete(DeleteBehavior.Cascade);
            ranking.HasOne<RankingMonth>().WithMany()
                .HasForeignKey(r => new { r.HijriYear, r.HijriMonth })
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<MonthlyUserStat>(stat =>
        {
            stat.HasKey(s => new { s.HijriYear, s.HijriMonth, s.UserId });
            stat.HasIndex(s => new { s.HijriYear, s.HijriMonth, s.FajrMosqueDays, s.Points, s.LongestStreak });
            stat.HasOne<AppUser>().WithMany().HasForeignKey(s => s.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<EncouragementTemplate>(template =>
        {
            template.HasKey(t => t.Id);
            template.Property(t => t.Category).HasMaxLength(24).IsUnicode(false).IsRequired();
            template.Property(t => t.Text).HasMaxLength(120).IsRequired();
            template.HasData(
                new EncouragementTemplate { Id = 1, Category = "encourage", Text = "شِد حيلك يا بطل", IsActive = true, SortOrder = 1 },
                new EncouragementTemplate { Id = 2, Category = "encourage", Text = "ربنا يثبّتك", IsActive = true, SortOrder = 2 },
                new EncouragementTemplate { Id = 3, Category = "after_prayer", Text = "تقبّل الله", IsActive = true, SortOrder = 3 },
                new EncouragementTemplate { Id = 4, Category = "inactive", Text = "إنت فين؟ مختفي ليه؟", IsActive = true, SortOrder = 4 },
                new EncouragementTemplate { Id = 5, Category = "general", Text = "جزاك الله خيرًا", IsActive = true, SortOrder = 5 }
            );
        });

        builder.Entity<EncouragementLog>(log =>
        {
            log.HasKey(l => l.Id);
            log.HasIndex(l => new { l.SenderId, l.RecipientId, l.CairoDate }).IsUnique();
            log.HasIndex(l => new { l.SenderId, l.CairoDate });
            log.HasOne<AppUser>().WithMany().HasForeignKey(l => l.SenderId).OnDelete(DeleteBehavior.NoAction);
            log.HasOne<AppUser>().WithMany().HasForeignKey(l => l.RecipientId).OnDelete(DeleteBehavior.NoAction);
            log.HasOne<Group>().WithMany().HasForeignKey(l => l.GroupId).OnDelete(DeleteBehavior.Cascade);
            log.HasOne<EncouragementTemplate>().WithMany().HasForeignKey(l => l.TemplateId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<GroupInactiveEncourageLog>(batch =>
        {
            batch.HasKey(b => b.Id);
            batch.HasIndex(b => new { b.GroupId, b.CairoDate }).IsUnique();
            batch.HasOne<Group>().WithMany().HasForeignKey(b => b.GroupId).OnDelete(DeleteBehavior.Cascade);
            batch.HasOne<EncouragementTemplate>().WithMany().HasForeignKey(b => b.TemplateId).OnDelete(DeleteBehavior.Restrict);
            batch.HasOne<AppUser>().WithMany().HasForeignKey(b => b.TriggeredById).OnDelete(DeleteBehavior.NoAction);
        });

        builder.Entity<GroupReport>(report =>
        {
            report.HasKey(r => r.Id);
            report.Property(r => r.Reason).HasMaxLength(32).IsUnicode(false).IsRequired();
            report.Property(r => r.Note).HasMaxLength(200);
            report.HasIndex(r => new { r.ReporterUserId, r.CairoDate });
            report.HasIndex(r => new { r.GroupId, r.ReporterUserId, r.ResolvedAt });
            report.HasOne<Group>().WithMany().HasForeignKey(r => r.GroupId).OnDelete(DeleteBehavior.Cascade);
            report.HasOne<AppUser>().WithMany().HasForeignKey(r => r.ReporterUserId).OnDelete(DeleteBehavior.NoAction);
            report.HasOne<AppUser>().WithMany().HasForeignKey(r => r.ResolvedById).OnDelete(DeleteBehavior.NoAction);
        });
    }
}
