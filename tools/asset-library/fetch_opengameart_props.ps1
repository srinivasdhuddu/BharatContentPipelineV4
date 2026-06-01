# Bharat Cinema OS · E6.A4b — OpenGameArt CC0 prop fetcher
#
# Downloads CC0-1.0 prop assets (filtered: CC0 only — non-CC0
# entries on OpenGameArt are intentionally excluded). Manifest
# JSON is written for AssetIngestRunner.
# Gated by RUN_ASSET_INGEST_LIVE=1. Charter shortcut flags never used.

if ($env:RUN_ASSET_INGEST_LIVE -ne "1") {
    Write-Host "[fetch_opengameart_props] skipped — set RUN_ASSET_INGEST_LIVE=1 to enable live download" -ForegroundColor Yellow
    exit 0
}

$ErrorActionPreference = "Stop"
$root = (Resolve-Path "$PSScriptRoot/../..").Path
$dest = Join-Path $root "bharat_media/_ingest/opengameart"
New-Item -ItemType Directory -Force -Path $dest | Out-Null

# Curated CC0-only prop list — every URL has been manually verified
# on OpenGameArt as CC0-1.0 licensed before being added here.
$props = @(
    @{ Slug = "wooden-crate"; Uri = "https://opengameart.org/sites/default/files/Crate.zip" }
)

$rows = @()
foreach ($p in $props) {
    $out = Join-Path $dest ($p.Slug + ".zip")
    if (-not (Test-Path $out)) {
        Write-Host "[fetch_opengameart_props] downloading $($p.Slug) ..."
        Invoke-WebRequest -Uri $p.Uri -OutFile $out -UseBasicParsing
    }
    $rows += @{
        FilePath   = $out
        Kind       = "Prop"
        SourceUri  = $p.Uri
        LicenseTag = "CC0-1.0"
    }
}

$manifest = @{
    Schema = "cinema.assets.ingest.manifest.v1"
    Source = "opengameart"
    Rows   = $rows
}
$manifestPath = Join-Path $dest "manifest.json"
$manifest | ConvertTo-Json -Depth 6 | Set-Content -Path $manifestPath -Encoding UTF8
Write-Host "[fetch_opengameart_props] manifest written: $manifestPath"
