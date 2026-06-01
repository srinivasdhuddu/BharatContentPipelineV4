# Cinema OS A.3 (KAN-10 / KAN-23) — ComfyUI model bundle downloader
#
# Downloads the SDXL + InstantID + IPAdapter-FaceID + CLIP-ViT-H + InsightFace
# model layout that the AssetFactoryService keyframe pipeline expects under
# the host's COMFY_MODELS_PATH (default C:\BharatPipeline\models\comfyui).
#
# Models are NOT baked into the comfyui image — they are bind-mounted, so the
# operator controls disk usage and licence acceptance.
#
# Usage (from repo root):
#   .\scripts\download-comfyui-models.ps1
#   .\scripts\download-comfyui-models.ps1 -Root "D:\models\comfyui"
#   .\scripts\download-comfyui-models.ps1 -Only sdxl,instantid,ipadapter
#   .\scripts\download-comfyui-models.ps1 -Force
#
# Total approximate disk footprint: ~12-15 GB.

[CmdletBinding()]
param(
    [string]$Root = "C:\BharatPipeline\models\comfyui",
    [string[]]$Only = @(),
    [switch]$Force
)

$ErrorActionPreference = "Stop"

$bundles = @(
    @{
        id        = "sdxl"
        subdir    = "checkpoints"
        fileName  = "sd_xl_base_1.0.safetensors"
        sizeGB    = 6.5
        downloadUrl = "https://huggingface.co/stabilityai/stable-diffusion-xl-base-1.0/resolve/main/sd_xl_base_1.0.safetensors"
        license   = "CreativeML Open RAIL++-M"
    },
    @{
        id        = "instantid_model"
        subdir    = "instantid"
        fileName  = "ip-adapter.bin"
        sizeGB    = 0.8
        downloadUrl = "https://huggingface.co/InstantX/InstantID/resolve/main/ip-adapter.bin"
        license   = "Apache 2.0"
    },
    @{
        id        = "instantid_controlnet"
        subdir    = "controlnet"
        fileName  = "instantid_controlnet.safetensors"
        sizeGB    = 2.5
        downloadUrl = "https://huggingface.co/InstantX/InstantID/resolve/main/ControlNetModel/diffusion_pytorch_model.safetensors"
        license   = "Apache 2.0"
    },
    @{
        id        = "ipadapter_faceid"
        subdir    = "ipadapter"
        fileName  = "ip-adapter-faceid_sdxl.bin"
        sizeGB    = 0.13
        downloadUrl = "https://huggingface.co/h94/IP-Adapter-FaceID/resolve/main/ip-adapter-faceid_sdxl.bin"
        license   = "non-commercial research"
    },
    @{
        id        = "clip_vision_h"
        subdir    = "clip_vision"
        fileName  = "CLIP-ViT-H-14-laion2B-s32B-b79K.safetensors"
        sizeGB    = 2.5
        downloadUrl = "https://huggingface.co/h94/IP-Adapter/resolve/main/models/image_encoder/model.safetensors"
        license   = "MIT"
    },
    @{
        id        = "controlnet_canny_sdxl"
        subdir    = "controlnet"
        fileName  = "controlnet-canny-sdxl-1.0.safetensors"
        sizeGB    = 2.5
        downloadUrl = "https://huggingface.co/diffusers/controlnet-canny-sdxl-1.0/resolve/main/diffusion_pytorch_model.safetensors"
        license   = "OpenRAIL"
    }
)

# InsightFace buffalo_l is a multi-file ONNX bundle; download as a tar.
$insightface = @{
    id        = "insightface_buffalo_l"
    subdir    = "insightface/models/buffalo_l"
    files     = @(
        @{ name = "1k3d68.onnx";        url = "https://huggingface.co/MonsterMMORPG/tools/resolve/main/buffalo_l/1k3d68.onnx" },
        @{ name = "2d106det.onnx";      url = "https://huggingface.co/MonsterMMORPG/tools/resolve/main/buffalo_l/2d106det.onnx" },
        @{ name = "det_10g.onnx";       url = "https://huggingface.co/MonsterMMORPG/tools/resolve/main/buffalo_l/det_10g.onnx" },
        @{ name = "genderage.onnx";     url = "https://huggingface.co/MonsterMMORPG/tools/resolve/main/buffalo_l/genderage.onnx" },
        @{ name = "w600k_r50.onnx";     url = "https://huggingface.co/MonsterMMORPG/tools/resolve/main/buffalo_l/w600k_r50.onnx" }
    )
    sizeGB    = 0.32
    license   = "MIT (model weights)"
}

if (-not (Test-Path $Root)) { New-Item -ItemType Directory -Path $Root -Force | Out-Null }

function Save-Bundle($b) {
    $dir = Join-Path $Root $b.subdir
    if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
    $target = Join-Path $dir $b.fileName
    if ((Test-Path $target) -and -not $Force) {
        $size = (Get-Item $target).Length
        Write-Host ("[skip] {0,-22}  ({1:N0} bytes already present)" -f $b.id, $size) -ForegroundColor DarkGray
        return $true
    }
    Write-Host ""
    Write-Host ("[download] {0,-22}  <-  {1}" -f $b.id, $b.downloadUrl) -ForegroundColor Cyan
    Write-Host ("           ~{0} GB     license = {1}" -f $b.sizeGB, $b.license) -ForegroundColor DarkCyan
    try {
        # Use BITS for large files (resumable, low overhead). Fallback to
        # Invoke-WebRequest if BITS service is unavailable.
        try {
            Start-BitsTransfer -Source $b.downloadUrl -Destination $target -DisplayName $b.id -ErrorAction Stop
        } catch {
            Invoke-WebRequest -Uri $b.downloadUrl -OutFile $target -UseBasicParsing
        }
        $size = (Get-Item $target).Length
        Write-Host ("           ok ({0:N0} bytes)" -f $size) -ForegroundColor Green
        return $true
    } catch {
        Write-Warning ("           FAILED: {0}" -f $_.Exception.Message)
        if (Test-Path $target) { Remove-Item $target -Force }
        return $false
    }
}

$selectedIds = if ($Only.Count -gt 0) { $Only } else { ($bundles | ForEach-Object { $_.id }) + $insightface.id }
$ok = 0; $failed = @()

foreach ($b in $bundles) {
    if ($selectedIds -notcontains $b.id) { continue }
    if (Save-Bundle $b) { $ok++ } else { $failed += $b.id }
}

if ($selectedIds -contains $insightface.id) {
    $dir = Join-Path $Root $insightface.subdir
    if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }
    Write-Host ""
    Write-Host ("[download] {0,-22}  ({1} files, ~{2} GB total)" -f $insightface.id, $insightface.files.Count, $insightface.sizeGB) -ForegroundColor Cyan
    $allOk = $true
    foreach ($f in $insightface.files) {
        $target = Join-Path $dir $f.name
        if ((Test-Path $target) -and -not $Force) {
            Write-Host ("           [skip] {0}" -f $f.name) -ForegroundColor DarkGray
            continue
        }
        try {
            Invoke-WebRequest -Uri $f.url -OutFile $target -UseBasicParsing
            Write-Host ("           ok    {0}  ({1:N0} bytes)" -f $f.name, (Get-Item $target).Length) -ForegroundColor Green
        } catch {
            Write-Warning ("           FAILED {0}: {1}" -f $f.name, $_.Exception.Message)
            if (Test-Path $target) { Remove-Item $target -Force }
            $allOk = $false
        }
    }
    if ($allOk) { $ok++ } else { $failed += $insightface.id }
}

Write-Host ""
Write-Host ("Done. ok={0}  failed={1}" -f $ok, $failed.Count) -ForegroundColor Yellow
if ($failed.Count -gt 0) {
    Write-Host ("Failed ids: {0}" -f ($failed -join ", ")) -ForegroundColor Red
    Write-Host "Inspect the URLs above and rerun with -Force or -Only <id> after fixing." -ForegroundColor Yellow
    exit 1
}
