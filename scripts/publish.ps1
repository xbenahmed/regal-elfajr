# Build Angular production assets into src/RegalElfajr.Api/wwwroot and publish the API for IIS upload.
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$webDir = Join-Path $root 'src\RegalElfajr.Api'
$spaDir = Join-Path $root 'src\RegalElfajr.Web'
$outDir = Join-Path $root 'publish'

Push-Location $spaDir
try {
    npm.cmd run build
    if ($LASTEXITCODE -ne 0) { throw "Angular build failed with exit code $LASTEXITCODE." }
}
finally {
    Pop-Location
}

if (Test-Path $outDir) {
    Remove-Item $outDir -Recurse -Force
}

dotnet publish (Join-Path $webDir 'RegalElfajr.Api.csproj') -c Release -o $outDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE." }

# Sanity check: ensure no local secrets files leaked into the publish artifact.
Get-ChildItem $outDir -Include 'secrets.json', '*.local.json', '.env*' -Recurse | ForEach-Object {
    Remove-Item $_.FullName -Force
}

Write-Host "Publish ready at: $outDir"
