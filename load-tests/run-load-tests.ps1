param(
  [ValidateSet('smoke', 'load-limited', 'load-raw', 'breakpoint', 'all')]
  [string]$Mode = 'all',
  [string]$BaseUrl = 'https://localhost:5190',
  [switch]$NoMemoryCap,
  [hashtable]$ApiEnv = @{}
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$apiProj = Join-Path $root 'src\RegalElfajr.Api'
$sqlScript = Join-Path $root 'scripts\migrate.sql'
$outDir = Join-Path $PSScriptRoot '.results'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

$k6Cmd = Get-Command k6 -ErrorAction SilentlyContinue
$k6 = if ($k6Cmd) { $k6Cmd.Source } else { $null }
if (-not $k6) {
  $candidate = Join-Path $env:ProgramFiles 'k6\k6.exe'
  if (Test-Path $candidate) { $k6 = $candidate } else { throw 'k6 is not installed. Run: winget install k6 --source winget' }
}

if ($BaseUrl -notmatch '^https?://(localhost|127\.0\.0\.1)(:\d+)?$') {
  throw "Refusing to run against non-local URL: $BaseUrl"
}

Write-Host '1. Preparing isolated throwaway database RegalElfajr_LoadTest via scripts/migrate.sql...'
$dbConn = 'Server=(localdb)\MSSQLLocalDB;Database=RegalElfajr_LoadTest;Trusted_Connection=True;TrustServerCertificate=True'
sqlcmd -b -I -S '(localdb)\MSSQLLocalDB' -Q "IF DB_ID(N'RegalElfajr_LoadTest') IS NOT NULL BEGIN ALTER DATABASE [RegalElfajr_LoadTest] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [RegalElfajr_LoadTest]; END; CREATE DATABASE [RegalElfajr_LoadTest];"
if ($LASTEXITCODE -ne 0) { throw 'Failed to recreate RegalElfajr_LoadTest on LocalDB.' }
sqlcmd -b -I -S '(localdb)\MSSQLLocalDB' -d 'RegalElfajr_LoadTest' -i $sqlScript
if ($LASTEXITCODE -ne 0) { throw 'Failed to apply scripts/migrate.sql to RegalElfajr_LoadTest.' }

Write-Host '2. Building Release configuration...'
dotnet build $apiProj -c Release
if ($LASTEXITCODE -ne 0) { throw 'dotnet build -c Release failed.' }

$rateLimitPolicies = @('global', 'push', 'push-test', 'login', 'register', 'recover', 'auth-general', 'sync', 'groups', 'groups-create', 'leaderboard', 'admin', 'admin-messages')

function Start-LoadApi([bool]$RaiseLimits) {
  $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
  $bytes = New-Object byte[] 16
  $rng.GetBytes($bytes)
  $rng.Dispose()
  $pass = 'LoadAdmin-' + [Convert]::ToBase64String($bytes)

  # Ephemeral in-memory P-256 VAPID keys so /api/push/public-key answers 200 in load tests without storing keys on disk.
  $ecdsa = [System.Security.Cryptography.ECDsa]::Create([System.Security.Cryptography.ECCurve+NamedCurves]::nistP256)
  $ep = $ecdsa.ExportParameters($true)
  $ecdsa.Dispose()
  $pubBytes = New-Object byte[] 65
  $pubBytes[0] = 0x04
  [Array]::Copy($ep.Q.X, 0, $pubBytes, 1, 32)
  [Array]::Copy($ep.Q.Y, 0, $pubBytes, 33, 32)
  $toB64Url = { param([byte[]]$b) [Convert]::ToBase64String($b).TrimEnd('=').Replace('+', '-').Replace('/', '_') }
  $vapidPub = & $toB64Url $pubBytes
  $vapidPriv = & $toB64Url $ep.D

  $savedEnv = @{}
  $envMap = @{
    ASPNETCORE_ENVIRONMENT = 'Staging'
    ASPNETCORE_URLS = $BaseUrl
    ConnectionStrings__Default = $dbConn
    'SuperAdmin__Email' = 'load-super@regal-elfajr.test'
    'SuperAdmin__Password' = $pass
    'SuperAdmin__DisplayName' = 'LoadAdmin'
    'Push__PublicKey' = $vapidPub
    'Push__PrivateKey' = $vapidPriv
    'Push__Subject' = 'mailto:load@regal-elfajr.test'
    'Logging__LogLevel__Microsoft.EntityFrameworkCore.Database.Command' = 'Warning'
    'Logging__LogLevel__RegalElfajr.Security.RateLimiting' = 'Warning'
  }
  if (-not $NoMemoryCap) {
    # 0x10000000 = 256 MiB managed GC heap ceiling (simulates 256 MB server tier)
    $envMap['DOTNET_GCHeapHardLimit'] = '0x10000000'
  } else {
    $envMap['DOTNET_GCHeapHardLimit'] = $null
  }
  foreach ($ek in $ApiEnv.Keys) {
    $envMap[$ek] = $ApiEnv[$ek]
  }
  foreach ($p in $rateLimitPolicies) {
    if ($RaiseLimits) {
      $envMap["Security__RateLimits__${p}__PermitLimit"] = '1000000'
      $envMap["Security__RateLimits__${p}__WindowSeconds"] = '60'
    } else {
      $envMap["Security__RateLimits__${p}__PermitLimit"] = $null
      $envMap["Security__RateLimits__${p}__WindowSeconds"] = $null
    }
  }

  $tag = if ($RaiseLimits) { 'raw' } else { 'limited' }
  $stdoutLog = Join-Path $outDir "api-$tag.out.log"
  $stderrLog = Join-Path $outDir "api-$tag.err.log"

  foreach ($k in $envMap.Keys) {
    $savedEnv[$k] = [Environment]::GetEnvironmentVariable($k, 'Process')
    [Environment]::SetEnvironmentVariable($k, $envMap[$k], 'Process')
  }

  try {
    $proc = Start-Process -FilePath 'dotnet' `
      -ArgumentList @('run', '--project', "`"$apiProj`"", '-c', 'Release', '--no-build', '--no-launch-profile') `
      -WorkingDirectory $root `
      -RedirectStandardOutput $stdoutLog `
      -RedirectStandardError $stderrLog `
      -PassThru -NoNewWindow
  } finally {
    foreach ($k in $savedEnv.Keys) {
      [Environment]::SetEnvironmentVariable($k, $savedEnv[$k], 'Process')
    }
  }

  $deadline = (Get-Date).AddSeconds(45)
  $ready = $false
  while ((Get-Date) -lt $deadline) {
    if ($proc.HasExited) {
      $errText = if (Test-Path $stderrLog) { Get-Content $stderrLog -Raw } else { '' }
      throw "API exited prematurely ($($proc.ExitCode)): $errText"
    }
    $code = & curl.exe -k -s -o NUL -w '%{http_code}' "$BaseUrl/api/health" 2>$null
    if ($code -eq '200') { $ready = $true; break }
    Start-Sleep -Milliseconds 300
  }
  if (-not $ready) {
    & taskkill /PID $proc.Id /T /F | Out-Null
    throw 'API /api/health timed out.'
  }

  $apiProc = Get-Process -Name 'RegalElfajr.Api' -ErrorAction SilentlyContinue | Sort-Object StartTime -Descending | Select-Object -First 1
  if ($null -eq $apiProc) { $apiProc = $proc }

  Write-Host "API started (tag=$tag, launcherPid=$($proc.Id), apiPid=$($apiProc.Id))"
  return @{ Process = $proc; ApiProcess = $apiProc; OutLog = $stdoutLog; ErrLog = $stderrLog }
}

function Stop-LoadApi($handle) {
  if ($null -eq $handle) { return }
  if (-not $handle.Process.HasExited) {
    & taskkill /PID $handle.Process.Id /T /F | Out-Null
  }
  Get-Process -Name 'RegalElfajr.Api' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
}

function Invoke-K6([string]$Name, [string]$Script, [hashtable]$Handle, [hashtable]$ExtraEnv = @{}) {
  $summary = Join-Path $outDir "$Name-summary.json"
  $k6Log = Join-Path $outDir "$Name-k6.log"
  $proc = $Handle.ApiProcess

  $saved = @{ BASE_URL = [Environment]::GetEnvironmentVariable('BASE_URL', 'Process') }
  [Environment]::SetEnvironmentVariable('BASE_URL', $BaseUrl, 'Process')
  foreach ($k in $ExtraEnv.Keys) {
    $saved[$k] = [Environment]::GetEnvironmentVariable($k, 'Process')
    [Environment]::SetEnvironmentVariable($k, $ExtraEnv[$k], 'Process')
  }

  $proc.Refresh()
  $cpuStart = $proc.TotalProcessorTime.TotalSeconds
  $sw = [System.Diagnostics.Stopwatch]::StartNew()
  try {
    $k6Proc = Start-Process -FilePath $k6 `
      -ArgumentList @('run', '--summary-export', "`"$summary`"", "`"$Script`"") `
      -WorkingDirectory $PSScriptRoot `
      -RedirectStandardOutput $k6Log `
      -PassThru -NoNewWindow
    $null = $k6Proc.Handle
  } finally {
    foreach ($k in $saved.Keys) { [Environment]::SetEnvironmentVariable($k, $saved[$k], 'Process') }
  }

  $maxWsMb = 0.0
  $maxPrivMb = 0.0
  while (-not $k6Proc.HasExited) {
    $proc.Refresh()
    if (-not $proc.HasExited) {
      $ws = [Math]::Round($proc.WorkingSet64 / 1MB, 1)
      $priv = [Math]::Round($proc.PrivateMemorySize64 / 1MB, 1)
      if ($ws -gt $maxWsMb) { $maxWsMb = $ws }
      if ($priv -gt $maxPrivMb) { $maxPrivMb = $priv }
    }
    Start-Sleep -Milliseconds 500
  }
  $k6Proc.WaitForExit()
  $sw.Stop()
  $proc.Refresh()
  $cpuDelta = [Math]::Round($proc.TotalProcessorTime.TotalSeconds - $cpuStart, 2)
  $cpuPct = [Math]::Round(($cpuDelta / [Math]::Max(0.1, $sw.Elapsed.TotalSeconds)) * 100.0, 1)

  Write-Host "[$Name] exit=$($k6Proc.ExitCode) elapsed=$([Math]::Round($sw.Elapsed.TotalSeconds,1))s cpu=${cpuDelta}s (${cpuPct}% avg across cores) maxWS=${maxWsMb}MB maxPriv=${maxPrivMb}MB"
  if (Test-Path $k6Log) { Get-Content $k6Log | Select-Object -Last 25 | ForEach-Object { Write-Host "  $_" } }
}

$modes = if ($Mode -eq 'all') { @('smoke', 'load-limited', 'load-raw', 'breakpoint') } else { @($Mode) }

if ($modes -contains 'smoke' -or $modes -contains 'load-limited') {
  $h = Start-LoadApi -RaiseLimits $false
  try {
    if ($modes -contains 'smoke') { Invoke-K6 -Name 'smoke' -Script (Join-Path $PSScriptRoot 'smoke.js') -Handle $h }
    if ($modes -contains 'load-limited') { Invoke-K6 -Name 'load-limited' -Script (Join-Path $PSScriptRoot 'load.js') -Handle $h -ExtraEnv @{ EXPECT_RATE_LIMITS = '1' } }
  } finally {
    Stop-LoadApi $h
  }
}

if ($modes -contains 'load-raw' -or $modes -contains 'breakpoint') {
  $h = Start-LoadApi -RaiseLimits $true
  try {
    if ($modes -contains 'load-raw') { Invoke-K6 -Name 'load-raw' -Script (Join-Path $PSScriptRoot 'load.js') -Handle $h -ExtraEnv @{ EXPECT_RATE_LIMITS = '0' } }
    if ($modes -contains 'breakpoint') { Invoke-K6 -Name 'breakpoint' -Script (Join-Path $PSScriptRoot 'breakpoint.js') -Handle $h }
  } finally {
    Stop-LoadApi $h
  }
}
