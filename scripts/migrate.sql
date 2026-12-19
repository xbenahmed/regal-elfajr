IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215174833_Initial'
)
BEGIN
    CREATE TABLE [AspNetRoles] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(256) NULL,
        [NormalizedName] nvarchar(256) NULL,
        [ConcurrencyStamp] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetRoles] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215174833_Initial'
)
BEGIN
    CREATE TABLE [AspNetUsers] (
        [Id] uniqueidentifier NOT NULL,
        [DisplayName] nvarchar(40) NOT NULL,
        [AvatarKey] nvarchar(32) NULL,
        [AvatarUrl] nvarchar(512) NULL,
        [Governorate] nvarchar(64) NULL,
        [Latitude] float NULL,
        [Longitude] float NULL,
        [ShowOnLeaderboard] bit NOT NULL,
        [RecoveryCodeHash] nvarchar(256) NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [LastSeenAt] datetimeoffset NOT NULL,
        [UserName] nvarchar(256) NULL,
        [NormalizedUserName] nvarchar(256) NULL,
        [Email] nvarchar(256) NULL,
        [NormalizedEmail] nvarchar(256) NULL,
        [EmailConfirmed] bit NOT NULL,
        [PasswordHash] nvarchar(max) NULL,
        [SecurityStamp] nvarchar(max) NULL,
        [ConcurrencyStamp] nvarchar(max) NULL,
        [PhoneNumber] nvarchar(max) NULL,
        [PhoneNumberConfirmed] bit NOT NULL,
        [TwoFactorEnabled] bit NOT NULL,
        [LockoutEnd] datetimeoffset NULL,
        [LockoutEnabled] bit NOT NULL,
        [AccessFailedCount] int NOT NULL,
        CONSTRAINT [PK_AspNetUsers] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215174833_Initial'
)
BEGIN
    CREATE TABLE [AspNetRoleClaims] (
        [Id] int NOT NULL IDENTITY,
        [RoleId] uniqueidentifier NOT NULL,
        [ClaimType] nvarchar(max) NULL,
        [ClaimValue] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetRoleClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetRoleClaims_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215174833_Initial'
)
BEGIN
    CREATE TABLE [AspNetUserClaims] (
        [Id] int NOT NULL IDENTITY,
        [UserId] uniqueidentifier NOT NULL,
        [ClaimType] nvarchar(max) NULL,
        [ClaimValue] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetUserClaims_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215174833_Initial'
)
BEGIN
    CREATE TABLE [AspNetUserLogins] (
        [LoginProvider] nvarchar(450) NOT NULL,
        [ProviderKey] nvarchar(450) NOT NULL,
        [ProviderDisplayName] nvarchar(max) NULL,
        [UserId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
        CONSTRAINT [FK_AspNetUserLogins_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215174833_Initial'
)
BEGIN
    CREATE TABLE [AspNetUserRoles] (
        [UserId] uniqueidentifier NOT NULL,
        [RoleId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_AspNetUserRoles] PRIMARY KEY ([UserId], [RoleId]),
        CONSTRAINT [FK_AspNetUserRoles_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_AspNetUserRoles_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215174833_Initial'
)
BEGIN
    CREATE TABLE [AspNetUserTokens] (
        [UserId] uniqueidentifier NOT NULL,
        [LoginProvider] nvarchar(450) NOT NULL,
        [Name] nvarchar(450) NOT NULL,
        [Value] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
        CONSTRAINT [FK_AspNetUserTokens_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215174833_Initial'
)
BEGIN
    CREATE INDEX [IX_AspNetRoleClaims_RoleId] ON [AspNetRoleClaims] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215174833_Initial'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [RoleNameIndex] ON [AspNetRoles] ([NormalizedName]) WHERE [NormalizedName] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215174833_Initial'
)
BEGIN
    CREATE INDEX [IX_AspNetUserClaims_UserId] ON [AspNetUserClaims] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215174833_Initial'
)
BEGIN
    CREATE INDEX [IX_AspNetUserLogins_UserId] ON [AspNetUserLogins] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215174833_Initial'
)
BEGIN
    CREATE INDEX [IX_AspNetUserRoles_RoleId] ON [AspNetUserRoles] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215174833_Initial'
)
BEGIN
    CREATE INDEX [EmailIndex] ON [AspNetUsers] ([NormalizedEmail]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215174833_Initial'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UserNameIndex] ON [AspNetUsers] ([NormalizedUserName]) WHERE [NormalizedUserName] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215174833_Initial'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261215174833_Initial', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215212837_AddPushSubscriptions'
)
BEGIN
    CREATE TABLE [PushSubscriptions] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NULL,
        [Endpoint] varchar(2048) NOT NULL,
        [EndpointHash] binary(32) NOT NULL,
        [P256dh] varchar(128) NOT NULL,
        [Auth] varchar(64) NOT NULL,
        [Governorate] varchar(64) NOT NULL,
        [TimeZone] varchar(64) NOT NULL,
        [Digits] varchar(4) NOT NULL,
        [FajrMinutes] smallint NULL,
        [DhuhrMinutes] smallint NULL,
        [AsrMinutes] smallint NULL,
        [MaghribMinutes] smallint NULL,
        [IshaMinutes] smallint NULL,
        [FajrLogReminder] bit NOT NULL,
        [FajrLoggedOn] date NULL,
        [LastReminderAt] datetimeoffset NOT NULL,
        [FailureCount] int NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [UpdatedAt] datetimeoffset NOT NULL,
        CONSTRAINT [PK_PushSubscriptions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PushSubscriptions_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215212837_AddPushSubscriptions'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PushSubscriptions_EndpointHash] ON [PushSubscriptions] ([EndpointHash]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215212837_AddPushSubscriptions'
)
BEGIN
    CREATE INDEX [IX_PushSubscriptions_UserId] ON [PushSubscriptions] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215212837_AddPushSubscriptions'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261215212837_AddPushSubscriptions', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215231604_AddAccountsAndSync'
)
BEGIN
    ALTER TABLE [PushSubscriptions] DROP CONSTRAINT [FK_PushSubscriptions_AspNetUsers_UserId];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215231604_AddAccountsAndSync'
)
BEGIN
    ALTER TABLE [AspNetUsers] ADD [MustChangePassword] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215231604_AddAccountsAndSync'
)
BEGIN
    ALTER TABLE [AspNetUsers] ADD [SettingsUpdatedAt] datetimeoffset NOT NULL DEFAULT '0001-01-01T00:00:00.0000000+00:00';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215231604_AddAccountsAndSync'
)
BEGIN
    ALTER TABLE [AspNetUsers] ADD [SyncVersion] bigint NOT NULL DEFAULT CAST(0 AS bigint);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215231604_AddAccountsAndSync'
)
BEGIN
    CREATE TABLE [DailyLogs] (
        [Id] bigint NOT NULL IDENTITY,
        [UserId] uniqueidentifier NOT NULL,
        [Date] date NOT NULL,
        [HabitKey] varchar(16) NOT NULL,
        [Value] int NOT NULL,
        [UpdatedAt] datetimeoffset NOT NULL,
        [Version] bigint NOT NULL,
        CONSTRAINT [PK_DailyLogs] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_DailyLogs_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215231604_AddAccountsAndSync'
)
BEGIN
    CREATE TABLE [DataProtectionKeys] (
        [Id] int NOT NULL IDENTITY,
        [FriendlyName] nvarchar(max) NULL,
        [Xml] nvarchar(max) NULL,
        CONSTRAINT [PK_DataProtectionKeys] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215231604_AddAccountsAndSync'
)
BEGIN
    CREATE TABLE [UserHabits] (
        [UserId] uniqueidentifier NOT NULL,
        [HabitKey] varchar(16) NOT NULL,
        [Enabled] bit NOT NULL,
        [DailyTarget] int NULL,
        CONSTRAINT [PK_UserHabits] PRIMARY KEY ([UserId], [HabitKey]),
        CONSTRAINT [FK_UserHabits_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215231604_AddAccountsAndSync'
)
BEGIN
    CREATE UNIQUE INDEX [IX_DailyLogs_UserId_Date_HabitKey] ON [DailyLogs] ([UserId], [Date], [HabitKey]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215231604_AddAccountsAndSync'
)
BEGIN
    CREATE INDEX [IX_DailyLogs_UserId_Version] ON [DailyLogs] ([UserId], [Version]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215231604_AddAccountsAndSync'
)
BEGIN
    ALTER TABLE [PushSubscriptions] ADD CONSTRAINT [FK_PushSubscriptions_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE SET NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215231604_AddAccountsAndSync'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261215231604_AddAccountsAndSync', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216062049_AddGroupsAndMessages'
)
BEGIN
    CREATE TABLE [Groups] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(60) NOT NULL,
        [Kind] varchar(16) NOT NULL,
        [Place] nvarchar(80) NULL,
        [InviteCode] varchar(16) NOT NULL,
        [CongratsTopN] int NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedById] uniqueidentifier NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        CONSTRAINT [PK_Groups] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Groups_AspNetUsers_CreatedById] FOREIGN KEY ([CreatedById]) REFERENCES [AspNetUsers] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216062049_AddGroupsAndMessages'
)
BEGIN
    CREATE TABLE [GroupAdmins] (
        [GroupId] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_GroupAdmins] PRIMARY KEY ([GroupId], [UserId]),
        CONSTRAINT [FK_GroupAdmins_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_GroupAdmins_Groups_GroupId] FOREIGN KEY ([GroupId]) REFERENCES [Groups] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216062049_AddGroupsAndMessages'
)
BEGIN
    CREATE TABLE [GroupMembers] (
        [GroupId] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [JoinedAt] datetimeoffset NOT NULL,
        [JoinedOn] date NOT NULL,
        CONSTRAINT [PK_GroupMembers] PRIMARY KEY ([GroupId], [UserId]),
        CONSTRAINT [FK_GroupMembers_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_GroupMembers_Groups_GroupId] FOREIGN KEY ([GroupId]) REFERENCES [Groups] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216062049_AddGroupsAndMessages'
)
BEGIN
    CREATE TABLE [Messages] (
        [Id] bigint NOT NULL IDENTITY,
        [ToUserId] uniqueidentifier NULL,
        [GroupId] uniqueidentifier NULL,
        [Kind] varchar(16) NOT NULL,
        [Title] nvarchar(80) NULL,
        [Body] nvarchar(500) NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [CreatedById] uniqueidentifier NULL,
        CONSTRAINT [PK_Messages] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Messages_AspNetUsers_CreatedById] FOREIGN KEY ([CreatedById]) REFERENCES [AspNetUsers] ([Id]),
        CONSTRAINT [FK_Messages_AspNetUsers_ToUserId] FOREIGN KEY ([ToUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_Messages_Groups_GroupId] FOREIGN KEY ([GroupId]) REFERENCES [Groups] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216062049_AddGroupsAndMessages'
)
BEGIN
    CREATE TABLE [MessageReads] (
        [MessageId] bigint NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [ReadAt] datetimeoffset NOT NULL,
        CONSTRAINT [PK_MessageReads] PRIMARY KEY ([MessageId], [UserId]),
        CONSTRAINT [FK_MessageReads_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]),
        CONSTRAINT [FK_MessageReads_Messages_MessageId] FOREIGN KEY ([MessageId]) REFERENCES [Messages] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216062049_AddGroupsAndMessages'
)
BEGIN
    CREATE INDEX [IX_GroupAdmins_UserId] ON [GroupAdmins] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216062049_AddGroupsAndMessages'
)
BEGIN
    CREATE INDEX [IX_GroupMembers_UserId] ON [GroupMembers] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216062049_AddGroupsAndMessages'
)
BEGIN
    CREATE INDEX [IX_Groups_CreatedById] ON [Groups] ([CreatedById]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216062049_AddGroupsAndMessages'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Groups_InviteCode] ON [Groups] ([InviteCode]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216062049_AddGroupsAndMessages'
)
BEGIN
    CREATE INDEX [IX_MessageReads_UserId] ON [MessageReads] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216062049_AddGroupsAndMessages'
)
BEGIN
    CREATE INDEX [IX_Messages_CreatedById] ON [Messages] ([CreatedById]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216062049_AddGroupsAndMessages'
)
BEGIN
    CREATE INDEX [IX_Messages_GroupId_Id] ON [Messages] ([GroupId], [Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216062049_AddGroupsAndMessages'
)
BEGIN
    CREATE INDEX [IX_Messages_ToUserId_Id] ON [Messages] ([ToUserId], [Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261216062049_AddGroupsAndMessages'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261216062049_AddGroupsAndMessages', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218090457_AddRankings'
)
BEGIN
    CREATE TABLE [AppSettings] (
        [Key] varchar(64) NOT NULL,
        [Value] nvarchar(256) NOT NULL,
        [UpdatedAt] datetimeoffset NOT NULL,
        CONSTRAINT [PK_AppSettings] PRIMARY KEY ([Key])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218090457_AddRankings'
)
BEGIN
    CREATE TABLE [RankingMonths] (
        [HijriYear] int NOT NULL,
        [HijriMonth] int NOT NULL,
        [FromDate] date NOT NULL,
        [ToDate] date NOT NULL,
        [HijriOffset] int NOT NULL,
        [FinalizedAt] datetimeoffset NOT NULL,
        [RankedUsers] int NOT NULL,
        CONSTRAINT [PK_RankingMonths] PRIMARY KEY ([HijriYear], [HijriMonth])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218090457_AddRankings'
)
BEGIN
    CREATE TABLE [MonthlyRankings] (
        [Id] bigint NOT NULL IDENTITY,
        [HijriYear] int NOT NULL,
        [HijriMonth] int NOT NULL,
        [GroupId] uniqueidentifier NULL,
        [UserId] uniqueidentifier NOT NULL,
        [Rank] int NOT NULL,
        [FajrMosqueDays] int NOT NULL,
        [Points] int NOT NULL,
        [LongestStreak] int NOT NULL,
        [CongratsSentAt] datetimeoffset NULL,
        [CongratsMessageId] bigint NULL,
        CONSTRAINT [PK_MonthlyRankings] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_MonthlyRankings_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_MonthlyRankings_Groups_GroupId] FOREIGN KEY ([GroupId]) REFERENCES [Groups] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_MonthlyRankings_RankingMonths_HijriYear_HijriMonth] FOREIGN KEY ([HijriYear], [HijriMonth]) REFERENCES [RankingMonths] ([HijriYear], [HijriMonth]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218090457_AddRankings'
)
BEGIN
    CREATE INDEX [IX_DailyLogs_Date] ON [DailyLogs] ([Date]) INCLUDE ([UserId], [HabitKey], [Value]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218090457_AddRankings'
)
BEGIN
    CREATE INDEX [IX_MonthlyRankings_GroupId] ON [MonthlyRankings] ([GroupId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218090457_AddRankings'
)
BEGIN
    CREATE INDEX [IX_MonthlyRankings_HijriYear_HijriMonth_GroupId_Rank] ON [MonthlyRankings] ([HijriYear], [HijriMonth], [GroupId], [Rank]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218090457_AddRankings'
)
BEGIN
    CREATE UNIQUE INDEX [IX_MonthlyRankings_HijriYear_HijriMonth_GroupId_UserId] ON [MonthlyRankings] ([HijriYear], [HijriMonth], [GroupId], [UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218090457_AddRankings'
)
BEGIN
    CREATE INDEX [IX_MonthlyRankings_UserId] ON [MonthlyRankings] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218090457_AddRankings'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261218090457_AddRankings', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218153757_AddUserTheme'
)
BEGIN
    ALTER TABLE [AspNetUsers] ADD [Theme] nvarchar(16) NOT NULL DEFAULT N'light';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218153757_AddUserTheme'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261218153757_AddUserTheme', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218205118_AddEncouragementTemplatesAndReports'
)
BEGIN
    ALTER TABLE [Messages] ADD [IsSystemMessage] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218205118_AddEncouragementTemplatesAndReports'
)
BEGIN
    ALTER TABLE [AspNetUsers] ADD [AllowEncouragement] bit NOT NULL DEFAULT CAST(1 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218205118_AddEncouragementTemplatesAndReports'
)
BEGIN
    CREATE TABLE [EncouragementTemplates] (
        [Id] int NOT NULL IDENTITY,
        [Category] varchar(24) NOT NULL,
        [Text] nvarchar(120) NOT NULL,
        [IsActive] bit NOT NULL,
        [SortOrder] int NOT NULL,
        CONSTRAINT [PK_EncouragementTemplates] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218205118_AddEncouragementTemplatesAndReports'
)
BEGIN
    CREATE TABLE [GroupReports] (
        [Id] bigint NOT NULL IDENTITY,
        [GroupId] uniqueidentifier NOT NULL,
        [ReporterUserId] uniqueidentifier NOT NULL,
        [Reason] varchar(32) NOT NULL,
        [Note] nvarchar(200) NULL,
        [CairoDate] date NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [ResolvedAt] datetimeoffset NULL,
        [ResolvedById] uniqueidentifier NULL,
        CONSTRAINT [PK_GroupReports] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_GroupReports_AspNetUsers_ReporterUserId] FOREIGN KEY ([ReporterUserId]) REFERENCES [AspNetUsers] ([Id]),
        CONSTRAINT [FK_GroupReports_AspNetUsers_ResolvedById] FOREIGN KEY ([ResolvedById]) REFERENCES [AspNetUsers] ([Id]),
        CONSTRAINT [FK_GroupReports_Groups_GroupId] FOREIGN KEY ([GroupId]) REFERENCES [Groups] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218205118_AddEncouragementTemplatesAndReports'
)
BEGIN
    CREATE TABLE [EncouragementLogs] (
        [Id] bigint NOT NULL IDENTITY,
        [SenderId] uniqueidentifier NOT NULL,
        [RecipientId] uniqueidentifier NOT NULL,
        [GroupId] uniqueidentifier NOT NULL,
        [TemplateId] int NOT NULL,
        [CairoDate] date NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        CONSTRAINT [PK_EncouragementLogs] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_EncouragementLogs_AspNetUsers_RecipientId] FOREIGN KEY ([RecipientId]) REFERENCES [AspNetUsers] ([Id]),
        CONSTRAINT [FK_EncouragementLogs_AspNetUsers_SenderId] FOREIGN KEY ([SenderId]) REFERENCES [AspNetUsers] ([Id]),
        CONSTRAINT [FK_EncouragementLogs_EncouragementTemplates_TemplateId] FOREIGN KEY ([TemplateId]) REFERENCES [EncouragementTemplates] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_EncouragementLogs_Groups_GroupId] FOREIGN KEY ([GroupId]) REFERENCES [Groups] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218205118_AddEncouragementTemplatesAndReports'
)
BEGIN
    CREATE TABLE [GroupInactiveEncourageLogs] (
        [Id] bigint NOT NULL IDENTITY,
        [GroupId] uniqueidentifier NOT NULL,
        [CairoDate] date NOT NULL,
        [TemplateId] int NOT NULL,
        [SentCount] int NOT NULL,
        [TriggeredById] uniqueidentifier NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        CONSTRAINT [PK_GroupInactiveEncourageLogs] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_GroupInactiveEncourageLogs_AspNetUsers_TriggeredById] FOREIGN KEY ([TriggeredById]) REFERENCES [AspNetUsers] ([Id]),
        CONSTRAINT [FK_GroupInactiveEncourageLogs_EncouragementTemplates_TemplateId] FOREIGN KEY ([TemplateId]) REFERENCES [EncouragementTemplates] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_GroupInactiveEncourageLogs_Groups_GroupId] FOREIGN KEY ([GroupId]) REFERENCES [Groups] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218205118_AddEncouragementTemplatesAndReports'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Category', N'IsActive', N'SortOrder', N'Text') AND [object_id] = OBJECT_ID(N'[EncouragementTemplates]'))
        SET IDENTITY_INSERT [EncouragementTemplates] ON;
    EXEC(N'INSERT INTO [EncouragementTemplates] ([Id], [Category], [IsActive], [SortOrder], [Text])
    VALUES (1, ''encourage'', CAST(1 AS bit), 1, N''شِد حيلك يا بطل''),
    (2, ''encourage'', CAST(1 AS bit), 2, N''ربنا يثبّتك''),
    (3, ''after_prayer'', CAST(1 AS bit), 3, N''تقبّل الله''),
    (4, ''inactive'', CAST(1 AS bit), 4, N''إنت فين؟ مختفي ليه؟''),
    (5, ''general'', CAST(1 AS bit), 5, N''جزاك الله خيرًا'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Category', N'IsActive', N'SortOrder', N'Text') AND [object_id] = OBJECT_ID(N'[EncouragementTemplates]'))
        SET IDENTITY_INSERT [EncouragementTemplates] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218205118_AddEncouragementTemplatesAndReports'
)
BEGIN
    CREATE INDEX [IX_EncouragementLogs_GroupId] ON [EncouragementLogs] ([GroupId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218205118_AddEncouragementTemplatesAndReports'
)
BEGIN
    CREATE INDEX [IX_EncouragementLogs_RecipientId] ON [EncouragementLogs] ([RecipientId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218205118_AddEncouragementTemplatesAndReports'
)
BEGIN
    CREATE INDEX [IX_EncouragementLogs_SenderId_CairoDate] ON [EncouragementLogs] ([SenderId], [CairoDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218205118_AddEncouragementTemplatesAndReports'
)
BEGIN
    CREATE UNIQUE INDEX [IX_EncouragementLogs_SenderId_RecipientId_CairoDate] ON [EncouragementLogs] ([SenderId], [RecipientId], [CairoDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218205118_AddEncouragementTemplatesAndReports'
)
BEGIN
    CREATE INDEX [IX_EncouragementLogs_TemplateId] ON [EncouragementLogs] ([TemplateId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218205118_AddEncouragementTemplatesAndReports'
)
BEGIN
    CREATE UNIQUE INDEX [IX_GroupInactiveEncourageLogs_GroupId_CairoDate] ON [GroupInactiveEncourageLogs] ([GroupId], [CairoDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218205118_AddEncouragementTemplatesAndReports'
)
BEGIN
    CREATE INDEX [IX_GroupInactiveEncourageLogs_TemplateId] ON [GroupInactiveEncourageLogs] ([TemplateId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218205118_AddEncouragementTemplatesAndReports'
)
BEGIN
    CREATE INDEX [IX_GroupInactiveEncourageLogs_TriggeredById] ON [GroupInactiveEncourageLogs] ([TriggeredById]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218205118_AddEncouragementTemplatesAndReports'
)
BEGIN
    CREATE INDEX [IX_GroupReports_GroupId_ReporterUserId_ResolvedAt] ON [GroupReports] ([GroupId], [ReporterUserId], [ResolvedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218205118_AddEncouragementTemplatesAndReports'
)
BEGIN
    CREATE INDEX [IX_GroupReports_ReporterUserId_CairoDate] ON [GroupReports] ([ReporterUserId], [CairoDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218205118_AddEncouragementTemplatesAndReports'
)
BEGIN
    CREATE INDEX [IX_GroupReports_ResolvedById] ON [GroupReports] ([ResolvedById]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218205118_AddEncouragementTemplatesAndReports'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261218205118_AddEncouragementTemplatesAndReports', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218220423_AddScalePrepTables'
)
BEGIN
    CREATE TABLE [MonthlyUserStats] (
        [HijriYear] int NOT NULL,
        [HijriMonth] int NOT NULL,
        [UserId] uniqueidentifier NOT NULL,
        [FajrMosqueDays] int NOT NULL,
        [Points] int NOT NULL,
        [LongestStreak] int NOT NULL,
        [UpdatedAt] datetimeoffset NOT NULL,
        CONSTRAINT [PK_MonthlyUserStats] PRIMARY KEY ([HijriYear], [HijriMonth], [UserId]),
        CONSTRAINT [FK_MonthlyUserStats_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218220423_AddScalePrepTables'
)
BEGIN
    CREATE TABLE [PushSendLogs] (
        [SubscriptionId] uniqueidentifier NOT NULL,
        [PrayerKey] varchar(16) NOT NULL,
        [CairoDate] date NOT NULL,
        [SentAt] datetimeoffset NOT NULL,
        CONSTRAINT [PK_PushSendLogs] PRIMARY KEY ([SubscriptionId], [PrayerKey], [CairoDate]),
        CONSTRAINT [FK_PushSendLogs_PushSubscriptions_SubscriptionId] FOREIGN KEY ([SubscriptionId]) REFERENCES [PushSubscriptions] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218220423_AddScalePrepTables'
)
BEGIN
    CREATE INDEX [IX_MonthlyUserStats_HijriYear_HijriMonth_FajrMosqueDays_Points_LongestStreak] ON [MonthlyUserStats] ([HijriYear], [HijriMonth], [FajrMosqueDays], [Points], [LongestStreak]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218220423_AddScalePrepTables'
)
BEGIN
    CREATE INDEX [IX_MonthlyUserStats_UserId] ON [MonthlyUserStats] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218220423_AddScalePrepTables'
)
BEGIN
    CREATE INDEX [IX_PushSendLogs_CairoDate] ON [PushSendLogs] ([CairoDate]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218220423_AddScalePrepTables'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261218220423_AddScalePrepTables', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218221718_OptimizeDailyLogIndexes'
)
BEGIN
    DROP INDEX [IX_DailyLogs_Date] ON [DailyLogs];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218221718_OptimizeDailyLogIndexes'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_DailyLogs_Date_FajrMosque] ON [DailyLogs] ([Date]) INCLUDE ([UserId]) WHERE [HabitKey] = ''fajr'' AND [Value] = 2');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261218221718_OptimizeDailyLogIndexes'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261218221718_OptimizeDailyLogIndexes', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219115241_AddUserPolishPrefs'
)
BEGIN
    ALTER TABLE [AspNetUsers] ADD [OnboardedAt] datetimeoffset NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219115241_AddUserPolishPrefs'
)
BEGIN
    ALTER TABLE [AspNetUsers] ADD [ZikrSize] int NOT NULL DEFAULT 21;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219115241_AddUserPolishPrefs'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261219115241_AddUserPolishPrefs', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219122456_AddPushReliabilityAndAzkar'
)
BEGIN
    ALTER TABLE [PushSubscriptions] ADD [AzkarAmLoggedOn] date NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219122456_AddPushReliabilityAndAzkar'
)
BEGIN
    ALTER TABLE [PushSubscriptions] ADD [AzkarAmMinutes] smallint NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219122456_AddPushReliabilityAndAzkar'
)
BEGIN
    ALTER TABLE [PushSubscriptions] ADD [AzkarPmLoggedOn] date NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219122456_AddPushReliabilityAndAzkar'
)
BEGIN
    ALTER TABLE [PushSubscriptions] ADD [AzkarPmMinutes] smallint NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219122456_AddPushReliabilityAndAzkar'
)
BEGIN
    ALTER TABLE [PushSubscriptions] ADD [DeviceHint] nvarchar(48) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219122456_AddPushReliabilityAndAzkar'
)
BEGIN
    ALTER TABLE [PushSubscriptions] ADD [LastSendAt] datetimeoffset NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219122456_AddPushReliabilityAndAzkar'
)
BEGIN
    ALTER TABLE [PushSubscriptions] ADD [LastSendStatus] varchar(32) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219122456_AddPushReliabilityAndAzkar'
)
BEGIN
    ALTER TABLE [PushSubscriptions] ADD [Paused] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219122456_AddPushReliabilityAndAzkar'
)
BEGIN
    ALTER TABLE [PushSubscriptions] ADD [ScheduledTestAt] datetimeoffset NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219122456_AddPushReliabilityAndAzkar'
)
BEGIN
    ALTER TABLE [PushSendLogs] ADD [Error] nvarchar(120) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219122456_AddPushReliabilityAndAzkar'
)
BEGIN
    ALTER TABLE [PushSendLogs] ADD [Status] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219122456_AddPushReliabilityAndAzkar'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261219122456_AddPushReliabilityAndAzkar', N'10.0.16');
END;

COMMIT;
GO

