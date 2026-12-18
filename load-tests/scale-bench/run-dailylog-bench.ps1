param(
  [int]$Users = 50000,
  [int]$Days = 90,
  [int]$HabitsPerDay = 3
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$sqlScript = Join-Path $root 'scripts\migrate.sql'
$dbName = 'RegalElfajr_ScaleBench'
$server = '(localdb)\MSSQLLocalDB'

Write-Host "1. Creating throwaway DB $dbName..."
sqlcmd -b -I -S $server -Q "IF DB_ID(N'$dbName') IS NOT NULL BEGIN ALTER DATABASE [$dbName] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$dbName]; END; CREATE DATABASE [$dbName];"
if ($LASTEXITCODE -ne 0) { throw "Failed to create $dbName" }

try {
  sqlcmd -b -I -S $server -d $dbName -i $sqlScript | Out-Null
  if ($LASTEXITCODE -ne 0) { throw "Failed to apply scripts/migrate.sql" }

  Write-Host "2. Seeding $Users users x $Days days x $HabitsPerDay habits/day ($($Users * $Days * $HabitsPerDay) rows)..."
  $sw = [System.Diagnostics.Stopwatch]::StartNew()

  $seedSql = @"
SET NOCOUNT ON;
-- Fast set-based seed into AspNetUsers (50k)
WITH N AS (
  SELECT TOP ($Users) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS i
  FROM sys.all_objects a CROSS JOIN sys.all_objects b
)
INSERT INTO dbo.AspNetUsers (
  Id, UserName, NormalizedUserName, Email, NormalizedEmail, EmailConfirmed,
  SecurityStamp, ConcurrencyStamp, PhoneNumberConfirmed, TwoFactorEnabled,
  LockoutEnabled, AccessFailedCount, DisplayName, ShowOnLeaderboard,
  Theme, AllowEncouragement, CreatedAt, LastSeenAt, SettingsUpdatedAt,
  SyncVersion, MustChangePassword
)
SELECT
  NEWID(),
  'u' + CAST(i AS varchar(12)) + '@bench.test',
  'U' + CAST(i AS varchar(12)) + '@BENCH.TEST',
  'u' + CAST(i AS varchar(12)) + '@bench.test',
  'U' + CAST(i AS varchar(12)) + '@BENCH.TEST',
  0, NEWID(), NEWID(), 0, 0, 1, 0,
  N'عضو ' + CAST(i AS nvarchar(12)),
  CASE WHEN i % 5 = 0 THEN 0 ELSE 1 END,
  N'light', 1,
  SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(),
  1, 0
FROM N;

-- Capture user ids with row number
SELECT Id, ROW_NUMBER() OVER (ORDER BY Id) AS rn INTO #U FROM dbo.AspNetUsers;

-- 90 days ending 2026-12-18
WITH D AS (
  SELECT TOP ($Days) DATEADD(DAY, -(ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) - 1), CAST('2026-12-18' AS date)) AS dt
  FROM sys.all_objects
),
H AS (
  SELECT HabitKey, Val FROM (VALUES
    ('fajr', 2),
    ('quran', 4),
    ('azkar_am', 1)
  ) v(HabitKey, Val)
)
INSERT INTO dbo.DailyLogs (UserId, [Date], HabitKey, [Value], UpdatedAt, [Version])
SELECT
  u.Id, d.dt, h.HabitKey,
  CASE WHEN h.HabitKey = 'fajr' THEN (u.rn % 3) ELSE h.Val END,
  SYSDATETIMEOFFSET(),
  1
FROM #U u
CROSS JOIN D d
CROSS JOIN H h;

UPDATE STATISTICS dbo.DailyLogs WITH FULLSCAN;
SELECT COUNT_BIG(*) AS TotalDailyLogRows FROM dbo.DailyLogs;
EXEC sp_spaceused N'dbo.DailyLogs';
"@
  sqlcmd -b -I -S $server -d $dbName -Q $seedSql
  if ($LASTEXITCODE -ne 0) { throw "Seed failed" }
  $sw.Stop()
  Write-Host "Seed finished in $([Math]::Round($sw.Elapsed.TotalSeconds, 1))s"

  Write-Host "3. Measuring query timings & logical reads (SET STATISTICS IO, TIME ON)..."
  $benchSql = @"
SET NOCOUNT ON;
DECLARE @sampleUser uniqueidentifier = (SELECT TOP 1 Id FROM dbo.AspNetUsers);
DECLARE @from date = '2026-11-19';
DECLARE @to date = '2026-12-18';
DECLARE @prevFrom date = '2026-10-20';
DECLARE @prevTo date = '2026-11-18';

SET STATISTICS IO ON;
SET STATISTICS TIME ON;

PRINT '--- Q1: Sync pull (single user, Version > 0) ---';
SELECT COUNT_BIG(*) AS Rows, MAX([Version]) AS MaxVer
FROM dbo.DailyLogs
WHERE UserId = @sampleUser AND [Version] > 0;

PRINT '--- Q2: MonthLedger raw scan (1 month, all 50k users) ---';
SELECT COUNT_BIG(*) AS Rows, SUM(CAST([Value] AS bigint)) AS SumVal
FROM dbo.DailyLogs
WHERE [Date] >= @from AND [Date] <= @to;

PRINT '--- Q3: My rank raw lookup (1 user, 1 month) ---';
SELECT COUNT_BIG(*) AS Rows, SUM(CAST([Value] AS bigint)) AS SumVal
FROM dbo.DailyLogs
WHERE UserId = @sampleUser AND [Date] >= @from AND [Date] <= @to;

PRINT '--- Q4: Monthly finalizer lookback scan (previous 30d fajr=2) ---';
SELECT COUNT_BIG(*) AS Rows, COUNT(DISTINCT UserId) AS Users
FROM dbo.DailyLogs
WHERE [Date] >= @prevFrom AND [Date] <= @prevTo AND HabitKey = 'fajr' AND [Value] = 2;

SET STATISTICS IO OFF;
SET STATISTICS TIME OFF;

SET SHOWPLAN_TEXT ON;
GO
DECLARE @sampleUser uniqueidentifier = NEWID();
DECLARE @from date = '2026-11-19';
DECLARE @to date = '2026-12-18';
SELECT [Date], HabitKey, [Value], UpdatedAt, [Version] FROM dbo.DailyLogs WHERE UserId = @sampleUser AND [Version] > 0;
SELECT UserId, [Date], HabitKey, [Value] FROM dbo.DailyLogs WHERE [Date] >= @from AND [Date] <= @to;
SELECT [Date], HabitKey, [Value] FROM dbo.DailyLogs WHERE UserId = @sampleUser AND [Date] >= @from AND [Date] <= @to;
SELECT UserId, [Date] FROM dbo.DailyLogs WHERE [Date] >= @from AND [Date] <= @to AND HabitKey = 'fajr' AND [Value] = 2;
GO
SET SHOWPLAN_TEXT OFF;
"@
  sqlcmd -b -I -S $server -d $dbName -Q $benchSql -y 0 -Y 0 | Out-File -FilePath (Join-Path $PSScriptRoot 'dailylog-bench.log') -Encoding utf8
  Get-Content (Join-Path $PSScriptRoot 'dailylog-bench.log') | Where-Object { $_ -match '^---|logical reads|elapsed time|CPU time' }
} finally {
  Write-Host "4. Dropping throwaway DB $dbName..."
  sqlcmd -S $server -Q "IF DB_ID(N'$dbName') IS NOT NULL BEGIN ALTER DATABASE [$dbName] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$dbName]; END;" | Out-Null
}
