param(
  [int]$Users = 20000,
  [int]$Days = 90
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$sqlScript = Join-Path $root 'scripts\migrate.sql'
$dbName = 'RegalElfajr_ScaleBench'
$server = '(localdb)\MSSQLLocalDB'

sqlcmd -b -I -S $server -Q "IF DB_ID(N'$dbName') IS NOT NULL BEGIN ALTER DATABASE [$dbName] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$dbName]; END; CREATE DATABASE [$dbName];" | Out-Null
try {
  sqlcmd -b -I -S $server -d $dbName -i $sqlScript | Out-Null

  $seedSql = @"
SET NOCOUNT ON;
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

SELECT Id, ROW_NUMBER() OVER (ORDER BY Id) AS rn INTO #U FROM dbo.AspNetUsers;

WITH D AS (
  SELECT TOP ($Days) DATEADD(DAY, -(ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) - 1), CAST('2026-12-18' AS date)) AS dt
  FROM sys.all_objects
),
H AS (
  SELECT HabitKey, Val FROM (VALUES ('fajr', 2), ('quran', 4), ('azkar_am', 1)) v(HabitKey, Val)
)
INSERT INTO dbo.DailyLogs (UserId, [Date], HabitKey, [Value], UpdatedAt, [Version])
SELECT u.Id, d.dt, h.HabitKey,
  CASE WHEN h.HabitKey = 'fajr' THEN (u.rn % 3) ELSE h.Val END,
  SYSDATETIMEOFFSET(), 1
FROM #U u CROSS JOIN D d CROSS JOIN H h;

UPDATE STATISTICS dbo.DailyLogs WITH FULLSCAN;
SELECT
  i.name AS IndexName,
  i.type_desc AS IndexType,
  SUM(ps.used_page_count) * 8.0 / 1024.0 AS UsedMB,
  SUM(ps.reserved_page_count) * 8.0 / 1024.0 AS ReservedMB
FROM sys.dm_db_partition_stats ps
JOIN sys.indexes i ON i.object_id = ps.object_id AND i.index_id = ps.index_id
WHERE ps.object_id = OBJECT_ID('dbo.DailyLogs')
GROUP BY i.name, i.type_desc
ORDER BY UsedMB DESC;
"@
  Write-Host "=== Per-index sizes BEFORE ($Users users x $Days days x 3 habits = $($Users*$Days*3) rows) ==="
  sqlcmd -b -I -S $server -d $dbName -Q $seedSql

  Write-Host "=== Query plans (SHOWPLAN_TEXT) ==="
  $planSql = @"
SET SHOWPLAN_TEXT ON;
GO
DECLARE @u uniqueidentifier = NEWID();
DECLARE @from date = '2026-11-19';
DECLARE @to date = '2026-12-18';
SELECT [Date], HabitKey, [Value], UpdatedAt, [Version] FROM dbo.DailyLogs WHERE UserId = @u AND [Version] > 0;
SELECT UserId, [Date], HabitKey, [Value] FROM dbo.DailyLogs WHERE [Date] >= @from AND [Date] <= @to;
SELECT [Date], HabitKey, [Value] FROM dbo.DailyLogs WHERE UserId = @u AND [Date] >= @from AND [Date] <= @to;
SELECT UserId, [Date] FROM dbo.DailyLogs WHERE [Date] >= @from AND [Date] <= @to AND HabitKey = 'fajr' AND [Value] = 2;
GO
SET SHOWPLAN_TEXT OFF;
"@
  sqlcmd -b -I -S $server -d $dbName -Q $planSql | Select-String -Pattern "SELECT |Index Seek|Index Scan|Clustered Index|Key Lookup"

  Write-Host "=== Testing AFTER: drop IX_DailyLogs_Date + add narrow filtered IX_DailyLogs_Date_FajrMosque ==="
  $afterSql = @"
DROP INDEX IX_DailyLogs_Date ON dbo.DailyLogs;
CREATE NONCLUSTERED INDEX IX_DailyLogs_Date_FajrMosque
  ON dbo.DailyLogs ([Date])
  INCLUDE (UserId)
  WHERE HabitKey = 'fajr' AND [Value] = 2;

SELECT
  i.name AS IndexName,
  i.type_desc AS IndexType,
  SUM(ps.used_page_count) * 8.0 / 1024.0 AS UsedMB,
  SUM(ps.reserved_page_count) * 8.0 / 1024.0 AS ReservedMB
FROM sys.dm_db_partition_stats ps
JOIN sys.indexes i ON i.object_id = ps.object_id AND i.index_id = ps.index_id
WHERE ps.object_id = OBJECT_ID('dbo.DailyLogs')
GROUP BY i.name, i.type_desc
ORDER BY UsedMB DESC;
"@
  sqlcmd -b -I -S $server -d $dbName -Q $afterSql
} finally {
  sqlcmd -S $server -Q "IF DB_ID(N'$dbName') IS NOT NULL BEGIN ALTER DATABASE [$dbName] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$dbName]; END;" | Out-Null
}
