# DEPLOY.8 — Backup script.
#
# Daily SQL Server full-backup + weekly bharat_media/assets/ snapshot.
# Designed to run from cron / Task Scheduler with the deployed stack live.
#
# Usage (manual):
#   pwsh -File ./scripts/backup.ps1
# Usage (scheduled — runs the appropriate cadence based on day-of-week):
#   pwsh -File ./scripts/backup.ps1 -Scheduled

[CmdletBinding()]
param(
    [switch]$Scheduled,
    [string]$BackupRoot = "$PSScriptRoot/../bharat_media/backups",
    [string]$AssetsRoot = "$PSScriptRoot/../bharat_media/assets",
    [string]$ContainerName = 'bharat_sqlserver',
    [string]$Database = 'BharatPipelineV3',
    [int]$RetentionDays = 30
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
Set-Location $repo

function Step($msg) { Write-Host "── $msg ──" -ForegroundColor Cyan }
function Ok($msg)   { Write-Host "✓ $msg" -ForegroundColor Green }
function Warn($msg) { Write-Host "⚠ $msg" -ForegroundColor Yellow }

$BackupRoot = (Resolve-Path -LiteralPath $BackupRoot -ErrorAction SilentlyContinue)?.Path ?? $BackupRoot
New-Item -ItemType Directory -Force -Path $BackupRoot -ErrorAction SilentlyContinue | Out-Null
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'

# ── 1. SQL Server full backup ────────────────────────────────────────────
Step "SQL backup → $Database"
$saPwd = $env:SA_PASSWORD; if (-not $saPwd) { $saPwd = 'YourPassword123!' }
$bakName = "$Database-$stamp.bak"
$bakInside = "/var/opt/mssql/backup/$bakName"

docker exec $ContainerName mkdir -p /var/opt/mssql/backup 2>$null | Out-Null
docker exec $ContainerName /opt/mssql-tools18/bin/sqlcmd `
    -S localhost -U sa -P $saPwd -C `
    -Q "BACKUP DATABASE [$Database] TO DISK = N'$bakInside' WITH INIT, COMPRESSION, CHECKSUM;" | Out-Null
if ($LASTEXITCODE -ne 0) { throw "BACKUP DATABASE failed (exit $LASTEXITCODE)." }

$bakHost = Join-Path $BackupRoot $bakName
docker cp "${ContainerName}:${bakInside}" "$bakHost"
if ($LASTEXITCODE -ne 0) { throw "docker cp failed." }
Ok "SQL backup → $bakHost ($((Get-Item $bakHost).Length / 1MB) MB rounded)"

# ── 2. Weekly assets rsync snapshot (Sundays only when -Scheduled) ──────
$doAssets = -not $Scheduled -or ((Get-Date).DayOfWeek -eq 'Sunday')
if ($doAssets -and (Test-Path $AssetsRoot)) {
    Step "Assets snapshot → $BackupRoot/assets-$stamp/"
    $dest = Join-Path $BackupRoot "assets-$stamp"
    # Robocopy is the Windows-native rsync; /MIR mirror, /MT multithread, /NFL NDL quiet.
    $null = robocopy $AssetsRoot $dest /MIR /MT:8 /NFL /NDL /NJH /NJS /NP
    if ($LASTEXITCODE -ge 8) { Warn "robocopy returned $LASTEXITCODE (>=8 = real errors)." }
    else { Ok "Assets snapshot done." }
} else {
    Warn 'Assets snapshot skipped (not Sunday or assets/ missing).'
}

# ── 3. Retention sweep ───────────────────────────────────────────────────
Step "Retention sweep (>$RetentionDays days)"
$cutoff = (Get-Date).AddDays(-$RetentionDays)
$swept = 0
Get-ChildItem -LiteralPath $BackupRoot -Force | Where-Object { $_.LastWriteTime -lt $cutoff } | ForEach-Object {
    Remove-Item -LiteralPath $_.FullName -Recurse -Force -ErrorAction SilentlyContinue
    $swept++
}
Ok "Retention swept $swept item(s) older than $RetentionDays days."

Step 'DONE'
Write-Host "✓ Backup complete @ $stamp" -ForegroundColor Green
