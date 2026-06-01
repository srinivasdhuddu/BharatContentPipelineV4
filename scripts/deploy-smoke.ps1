# DEPLOY.7 — Smoke-deploy script.
#
# Brings the full stack up against a fresh DB, runs HARNESS S01–S05 in
# baseline mode, captures key logs, tears the stack down, and exits non-zero
# on any failure.  Designed for nightly CI + the "fresh-laptop checkout" smoke
# of DEPLOY.9.
#
# Usage:
#   pwsh -File ./scripts/deploy-smoke.ps1
#   pwsh -File ./scripts/deploy-smoke.ps1 -KeepUp        # don't tear down on success
#   pwsh -File ./scripts/deploy-smoke.ps1 -SkipBuild     # use cached images

[CmdletBinding()]
param(
    [switch]$KeepUp,
    [switch]$SkipBuild,
    [int]$BootTimeoutSeconds = 300,
    [int]$HarnessTimeoutSeconds = 600
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
Set-Location $repo

function Step($msg) { Write-Host "── $msg ──" -ForegroundColor Cyan }
function Ok($msg)   { Write-Host "✓ $msg" -ForegroundColor Green }
function Die($msg, [int]$code = 1) { Write-Error $msg; if (-not $KeepUp) { Step "Tearing down"; docker compose down -v 2>$null }; exit $code }

# ── 1. Sanity ─────────────────────────────────────────────────────────────
Step 'Sanity checks'
docker version --format '{{.Server.Version}}' | Out-Null
if ($LASTEXITCODE -ne 0) { Die 'Docker engine not running.' }
Ok 'Docker engine reachable.'

# ── 2. Tear down any stale stack ─────────────────────────────────────────
Step 'Tear down any stale stack'
docker compose down -v 2>$null | Out-Null
Ok 'Stale stack cleared.'

# ── 3. Build images (unless -SkipBuild) ──────────────────────────────────
if (-not $SkipBuild) {
    Step 'Build images'
    docker compose build
    if ($LASTEXITCODE -ne 0) { Die 'Image build failed.' }
    Ok 'Images built.'
}

# ── 4. Bring stack up ────────────────────────────────────────────────────
Step "Compose up (timeout ${BootTimeoutSeconds}s)"
docker compose up -d
if ($LASTEXITCODE -ne 0) { Die 'docker compose up failed.' }

# Wait for ApiGateway /health.
$deadline = (Get-Date).AddSeconds($BootTimeoutSeconds)
$ready = $false
while ((Get-Date) -lt $deadline) {
    try {
        $r = Invoke-WebRequest 'http://localhost:5000/health' -TimeoutSec 5 -UseBasicParsing -ErrorAction Stop
        if ($r.StatusCode -eq 200) { $ready = $true; break }
    } catch { Start-Sleep -Seconds 5 }
}
if (-not $ready) {
    docker compose logs --tail=100 apigateway
    Die "ApiGateway did not reach /health=200 within ${BootTimeoutSeconds}s."
}
Ok 'ApiGateway is healthy.'

# ── 5. HARNESS scenarios (baseline mode — fast, no Testcontainers re-boot) ─
Step "HARNESS smoke (timeout ${HarnessTimeoutSeconds}s)"
$env:RUN_HARNESS_SMOKE = '1'
$harnessProcess = Start-Process -FilePath 'dotnet' -ArgumentList @(
    'test', 'tests/Harness/Harness.csproj',
    '--nologo', '-c', 'Release',
    '--filter', 'FullyQualifiedName~AllScenarios_Succeed_WithinBudget'
) -PassThru -NoNewWindow
if (-not $harnessProcess.WaitForExit($HarnessTimeoutSeconds * 1000)) {
    $harnessProcess.Kill()
    Die "HARNESS exceeded ${HarnessTimeoutSeconds}s budget."
}
Remove-Item Env:\RUN_HARNESS_SMOKE -ErrorAction SilentlyContinue
if ($harnessProcess.ExitCode -ne 0) { Die "HARNESS scenarios failed (exit $($harnessProcess.ExitCode))." }
Ok 'HARNESS S01–S05 green.'

# ── 6. Capture logs as artefacts ─────────────────────────────────────────
Step 'Capture logs'
$logDir = Join-Path $repo 'artefacts/deploy-smoke'
New-Item -ItemType Directory -Force -Path $logDir | Out-Null
docker compose ps --format json | Set-Content -Path (Join-Path $logDir 'compose-ps.json')
foreach ($svc in @('apigateway','orchestratorservice','contentservice','rabbitmq','sqlserver')) {
    docker compose logs --no-color --tail=500 $svc 2>$null |
        Set-Content -Path (Join-Path $logDir "$svc.log")
}
Ok "Logs captured under $logDir"

# ── 7. Tear down ─────────────────────────────────────────────────────────
if (-not $KeepUp) {
    Step 'Tear down'
    docker compose down -v
    Ok 'Stack down.'
} else {
    Write-Host '⚠ Stack left running (-KeepUp).  Run `make down` to clean up.' -ForegroundColor Yellow
}

Step 'DONE'
Write-Host '✓ deploy-smoke green.' -ForegroundColor Green
exit 0
