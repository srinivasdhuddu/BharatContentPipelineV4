# AL2 — Tier-C → AL2 migrator (PowerShell wrapper).
#
# Reads docs/TIER_C_ASSET_LEDGER.md, plans the move of every legacy entry
# whose sha is recorded (i.e. status != bootstrap-required) into the AL1
# canonical path layout under ${env:BHARAT_ASSETS}, then prints the plan.
#
# Default bcp47: hi-IN (Indic baseline for T07/T08/T09).
# Use -Bcp47 te-IN (etc.) to migrate into a different leaf.
#
# Reason-trace Ns="asset.tierc.migration.ps".  Charter rule #2: no -Force.
# Honesty rule: bootstrap-required entries are LISTED (not silently dropped).

[CmdletBinding()]
param(
    [string]$AssetRoot   = $(if ($env:BHARAT_ASSETS) { $env:BHARAT_ASSETS } else { 'C:\BharatPipeline\assets' }),
    [string]$LegacyRoot  = $(if ($env:BHARAT_MEDIA)  { $env:BHARAT_MEDIA }  else { 'C:\BharatPipeline\media' }),
    [string]$LedgerPath  = 'docs/TIER_C_ASSET_LEDGER.md',
    [string]$Bcp47       = 'hi-IN',
    [switch]$WhatIf
)

$ErrorActionPreference = 'Stop'
$Ns = 'asset.tierc.migration.ps'

if (-not (Test-Path -LiteralPath $LedgerPath -PathType Leaf)) {
    Write-Error "[$Ns] ledger not found: $LedgerPath"
    exit 1
}

Write-Host "[$Ns] asset root  : $AssetRoot"  -ForegroundColor Cyan
Write-Host "[$Ns] legacy root : $LegacyRoot"
Write-Host "[$Ns] bcp47       : $Bcp47"
Write-Host "[$Ns] ledger      : $LedgerPath"

# Parse the ```json block out of the markdown ledger.
$md = Get-Content -LiteralPath $LedgerPath -Raw
$open  = $md.IndexOf('```json')
$close = if ($open -ge 0) { $md.IndexOf('```', $open + 7) } else { -1 }
if ($open -lt 0 -or $close -lt 0) { Write-Error "[$Ns] no ```json fence in ledger"; exit 1 }
$json = $md.Substring($open + 7, $close - $open - 7)
$led  = $json | ConvertFrom-Json

$planned = 0; $skipped = 0
foreach ($e in $led.entries) {
    if (-not $e.sha256) {
        Write-Host "  SKIP (bootstrap) : $($e.id) — operator must run stage_assets.ps1 -RecordSha first" -ForegroundColor Yellow
        $skipped++
        continue
    }
    $kindFolder = switch ($e.kind) { 'rig' { 'rig' } 'hdri' { 'env_hdri' } default { $null } }
    if (-not $kindFolder) {
        Write-Host "  SKIP (kind?)     : $($e.id) — unknown legacy kind '$($e.kind)'" -ForegroundColor Yellow
        $skipped++
        continue
    }

    $fileName  = Split-Path -Leaf $e.path
    $nameStem  = [IO.Path]::GetFileNameWithoutExtension($fileName).ToLowerInvariant().Replace(' ','_')
    $rev       = if ($e.revision -lt 1) { 1 } else { [int]$e.revision }
    # Family path mirrors NativityFamilyTree (PS-side hardcoded for Indic baseline).
    $family = switch ($Bcp47) {
        'hi-IN' { 'universal/indic/indo-aryan/hi-IN' }
        'bn-IN' { 'universal/indic/indo-aryan/bn-IN' }
        'mr-IN' { 'universal/indic/indo-aryan/mr-IN' }
        'gu-IN' { 'universal/indic/indo-aryan/gu-IN' }
        'pa-IN' { 'universal/indic/indo-aryan/pa-IN' }
        'or-IN' { 'universal/indic/indo-aryan/or-IN' }
        'te-IN' { 'universal/indic/dravidian/te-IN' }
        'ta-IN' { 'universal/indic/dravidian/ta-IN' }
        'kn-IN' { 'universal/indic/dravidian/kn-IN' }
        'ml-IN' { 'universal/indic/dravidian/ml-IN' }
        'en-US' { 'universal/germanic/en-US' }
        default { $null }
    }
    if (-not $family) { Write-Error "[$Ns] unsupported bcp47 '$Bcp47'"; exit 1 }

    $srcAbs = Join-Path $LegacyRoot $e.path
    $dstAbs = Join-Path $AssetRoot (Join-Path $kindFolder (Join-Path ($family.Replace('/','\')) (Join-Path $nameStem (Join-Path "v$rev" $fileName))))

    Write-Host ("  PLAN [{0,-12}]: {1}" -f $e.id, $dstAbs) -ForegroundColor Green
    $planned++

    if (-not $WhatIf) {
        $dstDir = Split-Path -Parent $dstAbs
        New-Item -ItemType Directory -Path $dstDir -Force:$false -ErrorAction SilentlyContinue | Out-Null
        if (Test-Path -LiteralPath $srcAbs) {
            if (-not (Test-Path -LiteralPath $dstAbs)) {
                Copy-Item -LiteralPath $srcAbs -Destination $dstAbs
                Write-Host "       copied bytes ($([math]::Round((Get-Item $dstAbs).Length / 1MB, 2)) MB)"
            } else {
                Write-Host "       target exists, skip (use revision bump in ledger to re-stage)"
            }
        } else {
            Write-Host "       SOURCE MISSING ($srcAbs) — operator stage_assets.ps1 not yet run for this entry" -ForegroundColor Yellow
            $skipped++; $planned--
        }
    }
}

Write-Host ""
Write-Host "[$Ns] planned: $planned · skipped: $skipped" -ForegroundColor Cyan
