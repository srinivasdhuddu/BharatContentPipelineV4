# Bharat Cinema OS · E6.A4b — Poly Haven CC0 HDRI fetcher
#
# Downloads CC0-1.0 HDRI environments from polyhaven.com into
# bharat_media/_ingest/polyhaven/ and writes a manifest JSON.
# Gated by RUN_ASSET_INGEST_LIVE=1. Charter shortcut flags never used.

if ($env:RUN_ASSET_INGEST_LIVE -ne "1") {
    Write-Host "[fetch_polyhaven_hdri] skipped — set RUN_ASSET_INGEST_LIVE=1 to enable live download" -ForegroundColor Yellow
    exit 0
}

$ErrorActionPreference = "Stop"
$root = (Resolve-Path "$PSScriptRoot/../..").Path
$dest = Join-Path $root "bharat_media/_ingest/polyhaven"
New-Item -ItemType Directory -Force -Path $dest | Out-Null

# Curated CC0 HDRI list. Resolution pinned to 2k for ingest tests.
$hdris = @(
    @{ Slug = "studio_small_03";     Uri = "https://dl.polyhaven.org/file/ph-assets/HDRIs/hdr/2k/studio_small_03_2k.hdr" },
    @{ Slug = "kloppenheim_06_puresky"; Uri = "https://dl.polyhaven.org/file/ph-assets/HDRIs/hdr/2k/kloppenheim_06_puresky_2k.hdr" }
)

$rows = @()
foreach ($h in $hdris) {
    $out = Join-Path $dest ($h.Slug + "_2k.hdr")
    if (-not (Test-Path $out)) {
        Write-Host "[fetch_polyhaven_hdri] downloading $($h.Slug) ..."
        Invoke-WebRequest -Uri $h.Uri -OutFile $out -UseBasicParsing
    }
    $rows += @{
        FilePath   = $out
        Kind       = "EnvHdri"
        SourceUri  = $h.Uri
        LicenseTag = "CC0-1.0"
    }
}

$manifest = @{
    Schema = "cinema.assets.ingest.manifest.v1"
    Source = "polyhaven"
    Rows   = $rows
}
$manifestPath = Join-Path $dest "manifest.json"
$manifest | ConvertTo-Json -Depth 6 | Set-Content -Path $manifestPath -Encoding UTF8
Write-Host "[fetch_polyhaven_hdri] manifest written: $manifestPath"
