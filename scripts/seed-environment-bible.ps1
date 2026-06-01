# Cinema OS A.6 (KAN-6) — bulk-build all environment templates.
#
# What this does, per environment in EnvironmentFactoryService:
#   1. (one-time) downloads the spec's HDRI candidates (Polyhaven CC0) into
#      C:\BharatPipeline\assets\hdris\{envId}\.
#   2. POSTs /env/build to EnvironmentFactoryService -> template.blend + thumbnail.
#   3. POSTs /api/environment/matte to AssetFactoryService for each prompt in
#      the spec's mattePrompts list -> matte_00.png, matte_01.png, ...
#   4. POSTs each matte through LayerSplitService /split/json -> layer_split.json
#      (also produces depth via DepthService internally) so the parallax engine
#      can pick up these mattes immediately.
#   5. Writes a per-environment bundle file to the bible folder.
#   6. Updates bible.json with all 15 EnvironmentAsset entries so the rest of the
#      pipeline can resolve environments by id.
#
# Idempotent: skips per-env work if outputs exist unless -Force.

[CmdletBinding()]
param(
    [string] $EnvFactoryUrl    = "http://localhost:5028",
    [string] $AssetFactoryUrl  = "http://localhost:5005",
    [string] $LayerSplitUrl    = "http://localhost:5024",
    [string] $BiblePath        = "C:\BharatPipeline\assets\bible.json",
    [string] $HdriRoot         = "C:\BharatPipeline\assets\hdris",
    [string] $EnvAssetsRoot    = "C:\BharatPipeline\assets\environments",
    [string] $LoraFileName     = "ravi_varma.safetensors",
    [string[]] $OnlyEnvIds     = @(),
    [switch] $SkipMattes,
    [switch] $SkipLayerSplit,
    [switch] $Force
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

function Invoke-Json {
    param([string]$Method, [string]$Url, [object]$Body, [int]$TimeoutSec = 1800)
    $json = if ($Body) { $Body | ConvertTo-Json -Depth 8 } else { $null }
    Invoke-RestMethod -Method $Method -Uri $Url -Body $json -ContentType "application/json" -TimeoutSec $TimeoutSec
}

function To-ContainerPath([string]$hostPath) {
    $p = $hostPath -replace '\\','/'
    $p -replace '^[A-Za-z]:/BharatPipeline/assets', '/app/media'
}

# ─── 0. Service health ─────────────────────────────────────────────────────────
Write-Host "==> EnvironmentFactoryService at $EnvFactoryUrl ..." -ForegroundColor Cyan
$envHealth = Invoke-Json GET "$EnvFactoryUrl/healthz"
$envHealth | ConvertTo-Json -Depth 3 | Write-Host
if (-not $envHealth.blender) { throw "Blender not detected inside EnvironmentFactoryService." }
if ($envHealth.specsCount -lt 11) { throw "Expected ≥11 specs; got $($envHealth.specsCount)." }

# ─── 1. Pull all specs ─────────────────────────────────────────────────────────
$specsResp = Invoke-Json GET "$EnvFactoryUrl/env/specs"
$allSpecs = $specsResp.specs
if ($OnlyEnvIds.Count -gt 0) {
    $allSpecs = $allSpecs | Where-Object { $OnlyEnvIds -contains $_.id }
}
Write-Host "==> Will process $($allSpecs.Count) environments." -ForegroundColor Cyan

if (-not (Test-Path $HdriRoot))      { New-Item -ItemType Directory -Force -Path $HdriRoot      | Out-Null }
if (-not (Test-Path $EnvAssetsRoot)) { New-Item -ItemType Directory -Force -Path $EnvAssetsRoot | Out-Null }

# ─── 2. Per-env loop ───────────────────────────────────────────────────────────
$bundles = @()
foreach ($spec in $allSpecs) {
    $envId = $spec.id
    Write-Host ""
    Write-Host "─── $envId ($($spec.displayName)) ──────────────────────────────────────" -ForegroundColor Yellow

    # 2a. HDRIs — download Polyhaven CC0 candidates if not present.
    $envHdriDir = Join-Path $HdriRoot $envId
    if (-not (Test-Path $envHdriDir)) { New-Item -ItemType Directory -Force -Path $envHdriDir | Out-Null }
    $hdriHostPaths = @()
    foreach ($url in $spec.hdriCandidates) {
        $name = Split-Path $url -Leaf
        $dest = Join-Path $envHdriDir $name
        if ((Test-Path $dest) -and -not $Force) {
            Write-Host "  HDRI exists: $name" -ForegroundColor DarkGray
        } else {
            Write-Host "  HDRI download: $name" -ForegroundColor Green
            try {
                Invoke-WebRequest -Uri $url -OutFile $dest -TimeoutSec 300 -UseBasicParsing
            } catch {
                Write-Warning "    download failed: $url ($_)"
                continue
            }
        }
        $hdriHostPaths += $dest
    }

    # 2b. Build the .blend template.
    $envOutHost = Join-Path $EnvAssetsRoot $envId
    if (-not (Test-Path $envOutHost)) { New-Item -ItemType Directory -Force -Path $envOutHost | Out-Null }
    $blendHost = Join-Path $envOutHost "template.blend"
    $thumbHost = Join-Path $envOutHost "thumbnail.png"

    if ((Test-Path $blendHost) -and -not $Force) {
        Write-Host "  template.blend exists, skip build." -ForegroundColor DarkGray
    } else {
        $hdriContainer = if ($hdriHostPaths.Count -gt 0) { To-ContainerPath $hdriHostPaths[0] } else { $null }
        $body = @{ envId = $envId }
        if ($hdriContainer) { $body.hdriPath = $hdriContainer }
        Write-Host "  POST /env/build  hdri=$hdriContainer" -ForegroundColor Green
        $resp = Invoke-Json POST "$EnvFactoryUrl/env/build" $body -TimeoutSec 900
        Write-Host "    -> $($resp.templateBlendPath)  ($([math]::Round($resp.durationSec,1))s)"
    }

    # 2c. Mattes via ComfyUI (3 per env per spec).
    $matteEntries = @()
    if (-not $SkipMattes) {
        $idx = 0
        foreach ($prompt in $spec.mattePrompts) {
            $matteHost = Join-Path $envOutHost ("matte_{0:D2}.png" -f $idx)
            if ((Test-Path $matteHost) -and -not $Force) {
                Write-Host "    matte_{0:D2} exists, skip" -f $idx -ForegroundColor DarkGray
            } else {
                Write-Host "    POST /api/environment/matte  idx=$idx" -ForegroundColor Green
                try {
                    $resp = Invoke-Json POST "$AssetFactoryUrl/api/environment/matte" @{
                        envId         = $envId
                        index         = $idx
                        prompt        = $prompt
                        loraFileName  = $LoraFileName
                        seed          = 0
                    } -TimeoutSec 1200
                    Write-Host "      -> $($resp.publicUrl)"
                } catch {
                    Write-Warning "      matte gen failed (idx=$idx): $_"
                }
            }
            if (Test-Path $matteHost) {
                $matteEntries += @{ index = $idx; mattePngPath = $matteHost; prompt = $prompt }
            }
            $idx++
        }
    }

    # 2d. Pre-cache depth + layer split per matte.
    if (-not $SkipLayerSplit) {
        foreach ($m in $matteEntries) {
            $cacheJson = "$($m.mattePngPath).split.json"
            if ((Test-Path $cacheJson) -and -not $Force) { continue }
            try {
                Write-Host "    layer-split  matte_{0:D2}" -f $m.index -ForegroundColor Green
                $form = @{
                    file = Get-Item $m.mattePngPath
                }
                $resp = Invoke-RestMethod -Method POST -Uri "$LayerSplitUrl/split/json" -Form $form -TimeoutSec 600
                $resp | ConvertTo-Json -Depth 8 | Out-File $cacheJson -Encoding utf8
                $m.layerSplitJsonPath = $cacheJson
            } catch {
                Write-Warning "      layer-split failed: $_"
            }
        }
    }

    # 2e. Bundle file alongside outputs.
    $bundle = [pscustomobject]@{
        envId             = $envId
        displayName       = $spec.displayName
        templateBlendPath = $blendHost
        thumbnailPath     = $thumbHost
        hdris             = $hdriHostPaths
        mattes            = $matteEntries
        generatedUtc      = (Get-Date).ToUniversalTime().ToString("o")
    }
    $bundlePath = Join-Path $envOutHost "bundle.json"
    $bundle | ConvertTo-Json -Depth 8 | Out-File $bundlePath -Encoding utf8
    $bundles += $bundle
}

# ─── 3. Update bible.json with EnvironmentAsset records ───────────────────────
Write-Host ""
Write-Host "==> Updating bible at $BiblePath ..." -ForegroundColor Cyan
$bible = if (Test-Path $BiblePath) { Get-Content $BiblePath -Raw | ConvertFrom-Json } else {
    [pscustomobject]@{ version = 1; updatedUtc = (Get-Date).ToUniversalTime().ToString("o"); characters = @(); environments = @() }
}
if (-not $bible.PSObject.Properties.Name -contains 'environments') {
    $bible | Add-Member -NotePropertyName environments -NotePropertyValue @() -Force
}
$envList = New-Object System.Collections.Generic.List[object]
foreach ($b in $bundles) {
    $envList.Add([pscustomobject]@{
        id              = $b.envId
        displayName     = $b.displayName
        folderPath      = (Split-Path $b.templateBlendPath -Parent)
        blendTemplatePath = $b.templateBlendPath
        hdris           = $b.hdris
        mattePaintings  = ($b.mattes | ForEach-Object { $_.mattePngPath })
        hash            = ([guid]::NewGuid().ToString("N"))
    })
}
$bible.environments = $envList
$bible.updatedUtc = (Get-Date).ToUniversalTime().ToString("o")
$bible | ConvertTo-Json -Depth 10 | Out-File $BiblePath -Encoding utf8

Write-Host "==> Done. $($bundles.Count) environments registered in bible." -ForegroundColor Cyan
Write-Host "    Inspect:  $BiblePath"
