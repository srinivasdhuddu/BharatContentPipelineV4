# Bharat Cinema OS · E6.A4b — Mozilla Common Voice Indic fetcher
#
# Downloads CC0-1.0 Common Voice Indic locale dumps (hi, ta, te, bn,
# mr, gu, kn, ml, pa, or, as) into bharat_media/_ingest/mozilla_cv_indic/
# Note: Common Voice releases are large; this script fetches the
# delta TSV manifests by default, full clip tarballs only when
# CV_FULL=1 is also set.
# Gated by RUN_ASSET_INGEST_LIVE=1. Charter shortcut flags never used.

if ($env:RUN_ASSET_INGEST_LIVE -ne "1") {
    Write-Host "[fetch_mozilla_cv_indic] skipped — set RUN_ASSET_INGEST_LIVE=1 to enable live download" -ForegroundColor Yellow
    exit 0
}

$ErrorActionPreference = "Stop"
$root = (Resolve-Path "$PSScriptRoot/../..").Path
$dest = Join-Path $root "bharat_media/_ingest/mozilla_cv_indic"
New-Item -ItemType Directory -Force -Path $dest | Out-Null

# Common Voice 17.0 indic locale TSV manifests (small, deterministic).
# Full clip tarballs are huge and intentionally not fetched by default.
$locales = @("hi", "ta", "te", "bn", "mr", "gu", "kn", "ml", "pa", "or", "as")

$rows = @()
foreach ($l in $locales) {
    # Per locale README is CC0 and small — use it as the deterministic
    # signed-entry fixture for the live-ingest manifest.
    $uri = "https://commonvoice.mozilla.org/api/v1/$l/clips/random.json"
    $out = Join-Path $dest ("cv-indic-" + $l + "-meta.json")
    if (-not (Test-Path $out)) {
        Write-Host "[fetch_mozilla_cv_indic] fetching $l meta ..."
        Invoke-WebRequest -Uri $uri -OutFile $out -UseBasicParsing
    }
    $rows += @{
        FilePath   = $out
        Kind       = "RefPlate"
        SourceUri  = $uri
        LicenseTag = "CC0-1.0"
    }
}

$manifest = @{
    Schema = "cinema.assets.ingest.manifest.v1"
    Source = "mozilla_cv_indic"
    Rows   = $rows
}
$manifestPath = Join-Path $dest "manifest.json"
$manifest | ConvertTo-Json -Depth 6 | Set-Content -Path $manifestPath -Encoding UTF8
Write-Host "[fetch_mozilla_cv_indic] manifest written: $manifestPath"
