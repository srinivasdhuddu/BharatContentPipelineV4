# BNOS Phase I §H-5 — fast in-process smoke runner.
#
# Runs only the tests gated by [Trait("Category","Smoke")] in the
# IntegrationTests project. No Docker, no DB, no Kestrel — pure in-process
# end-to-end pipeline checks (today: PlanToRenderSmokeTests).
#
# This is the "1-minute confidence" loop you should run on every fresh
# checkout, every CI nightly, and immediately after any change that
# touches the ADR-0012 chokepoint (NarrativeService / DefaultCinematicConductor).
#
# For the FULL container-based smoke (boots compose, hits ApiGateway,
# runs HARNESS S01–S05), use scripts/deploy-smoke.ps1 instead.
#
# Usage:
#   pwsh -File ./scripts/smoke.ps1
#   pwsh -File ./scripts/smoke.ps1 -NoBuild     # skip the build step

[CmdletBinding()]
param(
    [switch]$NoBuild
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
Set-Location $repo

function Step($msg) { Write-Host "── $msg ──" -ForegroundColor Cyan }
function Ok($msg)   { Write-Host "PASS $msg" -ForegroundColor Green }
function Die($msg)  { Write-Error $msg; exit 1 }

$proj = 'tests/IntegrationTests/IntegrationTests.csproj'

if (-not $NoBuild) {
    Step 'Build IntegrationTests'
    dotnet build $proj -nologo --verbosity quiet
    if ($LASTEXITCODE -ne 0) { Die 'Build failed.' }
    Ok 'Build clean.'
}

Step 'Run Smoke-trait tests'
dotnet test $proj --no-build --filter 'Category=Smoke' --verbosity quiet
if ($LASTEXITCODE -ne 0) { Die 'Smoke tests failed.' }

Ok 'Smoke green — in-process plan-to-render pipeline is render-ready.'
