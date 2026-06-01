# Bharat Cinema OS · E6.A4b — Kenney CC0 sprite fetcher
#
# Downloads vetted CC0 sprite/asset packs from kenney.nl into
# bharat_media/_ingest/kenney/ and writes a manifest JSON ready
# for AssetIngestRunner to consume. License pinned to CC0-1.0.
#
# Gated by RUN_ASSET_INGEST_LIVE=1. Charter shortcut flags are never
# used. No CI execution: this script is invoked manually during
# corpus expansion. Tested only by lint (existence + flag presence).

if ($env:RUN_ASSET_INGEST_LIVE -ne "1") {
    Write-Host "[fetch_kenney_sprites] skipped — set RUN_ASSET_INGEST_LIVE=1 to enable live download" -ForegroundColor Yellow
    exit 0
}

$ErrorActionPreference = "Stop"
$root = (Resolve-Path "$PSScriptRoot/../..").Path
$dest = Join-Path $root "bharat_media/_ingest/kenney"
New-Item -ItemType Directory -Force -Path $dest | Out-Null

# Curated CC0 pack list. Update by adding entries — no upstream auto-discovery.
$packs = @(
    @{ Name = "platformer-pack-redux";    Uri = "https://kenney.nl/media/pages/assets/platformer-pack-redux/cb1f43a8b6-1759906300/platformer-pack-redux.zip" },
    @{ Name = "ui-pack";                  Uri = "https://kenney.nl/media/pages/assets/ui-pack/cb6f9c0c33-1759906300/ui-pack.zip" }
)

$rows = @()
foreach ($p in $packs) {
    $out = Join-Path $dest ($p.Name + ".zip")
    if (-not (Test-Path $out)) {
        Write-Host "[fetch_kenney_sprites] downloading $($p.Name) ..."
        Invoke-WebRequest -Uri $p.Uri -OutFile $out -UseBasicParsing
    }
    $rows += @{
        FilePath   = $out
        Kind       = "Sprite3D"
        SourceUri  = $p.Uri
        LicenseTag = "CC0-1.0"
    }
}

$manifest = @{
    Schema = "cinema.assets.ingest.manifest.v1"
    Source = "kenney"
    Rows   = $rows
}
$manifestPath = Join-Path $dest "manifest.json"
$manifest | ConvertTo-Json -Depth 6 | Set-Content -Path $manifestPath -Encoding UTF8
Write-Host "[fetch_kenney_sprites] manifest written: $manifestPath"
