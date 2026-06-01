# Cinema OS A.2 (KAN-5) - LoRA bundle downloader
#
# Downloads the curated Indian art-style LoRAs into the StyleService's manifest
# root. The StyleService computes IsAvailable per bundle by checking whether the
# .safetensors file exists at this path - until you run this script, the LoRAs
# show as "unavailable" in the UX picker.
#
# Usage (from repo root):
#   .\scripts\download-loras.ps1
#   .\scripts\download-loras.ps1 -Root "D:\models\loras"
#   .\scripts\download-loras.ps1 -Only ravi_varma,madhubani
#
# The script reads `manifest.json` (auto-seeded by StyleService on first start)
# and follows each entry's DownloadUrl. If you don't have StyleService running
# yet, pass -SeedManifest to write the default manifest before downloading.

[CmdletBinding()]
param(
    [string]$Root = "C:\BharatPipeline\models\loras",
    [string[]]$Only = @(),
    [switch]$SeedManifest,
    [switch]$Force
)

$ErrorActionPreference = "Stop"

$manifestPath = Join-Path $Root "manifest.json"
if (-not (Test-Path $Root)) {
    New-Item -ItemType Directory -Path $Root -Force | Out-Null
}

# Default manifest - kept in sync with StyleService.Services.LoraStyleRegistry.SeedDefaults().
# If you edit one, edit both.
$defaultManifest = @{
    version = 1
    bundles = @(
        @{
            id = "ravi_varma"
            displayName = "Raja Ravi Varma - painterly oil"
            fileName = "ravi_varma.safetensors"
            downloadUrl = "https://huggingface.co/artificialguybr/IndianArtStyleLoRA/resolve/main/IndianArtStyle.safetensors"
            sourceUrl = "https://huggingface.co/artificialguybr/IndianArtStyleLoRA"
            license = "CreativeML Open RAIL-M"
        },
        @{
            id = "pattachitra"
            displayName = "Pattachitra (Odisha scroll) - folk lineart"
            fileName = "pattachitra.safetensors"
            downloadUrl = "https://huggingface.co/proxima/pattachitra-lora/resolve/main/pattachitra.safetensors"
            sourceUrl = "https://huggingface.co/proxima/pattachitra-lora"
            license = "CC-BY-4.0"
        },
        @{
            id = "madhubani"
            displayName = "Madhubani / Mithila - geometric folk"
            fileName = "madhubani.safetensors"
            downloadUrl = "https://huggingface.co/proxima/madhubani-lora/resolve/main/madhubani.safetensors"
            sourceUrl = "https://huggingface.co/proxima/madhubani-lora"
            license = "CC-BY-4.0"
        },
        @{
            id = "anime_myth"
            displayName = "Anime Mythology - Studio cinematic"
            fileName = "anime_myth.safetensors"
            downloadUrl = "https://civitai.com/api/download/models/anime-mythology-sdxl-v1"
            sourceUrl = "https://civitai.com/models/anime-mythology"
            license = "CreativeML Open RAIL-M"
        }
    )
}

if ($SeedManifest -or -not (Test-Path $manifestPath)) {
    Write-Host "Seeding manifest at $manifestPath" -ForegroundColor Cyan
    $defaultManifest | ConvertTo-Json -Depth 6 | Set-Content -Path $manifestPath -Encoding UTF8
}

$manifest = Get-Content $manifestPath -Raw | ConvertFrom-Json
$bundles = $manifest.bundles

if ($Only.Count -gt 0) {
    $bundles = $bundles | Where-Object { $Only -contains $_.id }
}

$downloaded = 0
$skipped    = 0
$failed     = @()

foreach ($b in $bundles) {
    $target = Join-Path $Root $b.fileName
    if ((Test-Path $target) -and -not $Force) {
        $size = (Get-Item $target).Length
        Write-Host ("[skip] {0}  ({1:N0} bytes already present)" -f $b.id, $size) -ForegroundColor DarkGray
        $skipped++
        continue
    }

    Write-Host ""
    Write-Host ("[download] {0}  <-  {1}" -f $b.id, $b.downloadUrl) -ForegroundColor Cyan
    Write-Host ("           license = {0}    source = {1}" -f $b.license, $b.sourceUrl) -ForegroundColor DarkCyan

    try {
        # NOTE: Civitai requires an API token for authenticated downloads.
        #       Set $env:CIVITAI_TOKEN before running, and the script will pass it.
        $headers = @{}
        if ($b.downloadUrl -like "*civitai.com*" -and $env:CIVITAI_TOKEN) {
            $headers["Authorization"] = "Bearer $($env:CIVITAI_TOKEN)"
        }
        Invoke-WebRequest -Uri $b.downloadUrl -OutFile $target -Headers $headers -UseBasicParsing
        $size = (Get-Item $target).Length
        Write-Host ("           ok ({0:N0} bytes)" -f $size) -ForegroundColor Green
        $downloaded++
    }
    catch {
        Write-Warning ("           FAILED: {0}" -f $_.Exception.Message)
        if (Test-Path $target) { Remove-Item $target -Force }
        $failed += $b.id
    }
}

Write-Host ""
Write-Host ("Done. downloaded={0}  skipped={1}  failed={2}" -f $downloaded, $skipped, $failed.Count) `
    -ForegroundColor Yellow
if ($failed.Count -gt 0) {
    Write-Host ("Failed ids: {0}" -f ($failed -join ", ")) -ForegroundColor Red
    Write-Host "Inspect the source URLs in $manifestPath and rerun with -Force after fixing." -ForegroundColor Yellow
    exit 1
}
