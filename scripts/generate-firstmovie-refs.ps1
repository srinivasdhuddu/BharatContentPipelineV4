# Cinema OS A.3 (KAN-23) — generate canonical FirstMovie reference faces
#
# Submits a basic SDXL text-to-image workflow to the local ComfyUI (port 5022)
# for each of krishna / arjuna / narrator using the prompt descriptors locked
# in src/AssetFactoryService/Services/FirstMovie/FirstMovieReferenceFaces.cs,
# polls /history until the job completes, downloads the PNG, and copies it
# into the bharat_media volume at /app/media/firstmovie/refs/{id}.png so the
# AssetFactoryService keyframe pipeline can identity-lock from it.
#
# Real model output — no silent placeholder.
#
# Requires: ComfyUI healthy at http://localhost:5022 with WEB_ENABLE_AUTH=false
# and SDXL base in models/checkpoints/sd_xl_base_1.0.safetensors.

[CmdletBinding()]
param(
    [string]$ComfyHost = "http://localhost:5022",
    [string]$Container = "bharat_factory",
    [int]$Steps = 28
)

$ErrorActionPreference = "Stop"

$characters = @(
    @{
        id     = "krishna"
        prompt = "young Lord Krishna, soft cobalt-blue skin, peacock feather in dark curly hair, golden silk dhoti, gentle smile, large lotus eyes, museum-quality Indian academic realism, painterly oil portrait, head and shoulders, neutral background, sharp focus on face"
        neg    = "blurry, deformed face, multiple faces, low quality, watermark, signature, extra limbs"
    },
    @{
        id     = "arjuna"
        prompt = "young warrior prince Arjuna, athletic build, cream-gold dhoti with armoured chest-plate, intense focused eyes, bow on his back, painterly oil portrait, classical Indian realism, head and shoulders, neutral background, sharp focus on face"
        neg    = "blurry, deformed face, multiple faces, low quality, watermark, signature, extra limbs"
    },
    @{
        id     = "narrator"
        prompt = "wise mature Indian woman storyteller, kind expression, deep knowing eyes, traditional cream sari with maroon border, soft warm rim light, painterly portrait, head and shoulders, neutral background, sharp focus on face"
        neg    = "blurry, deformed face, multiple faces, low quality, watermark, signature, young, child"
    }
)

function Submit-Workflow($prompt, $neg) {
    $seed = Get-Random -Minimum 1 -Maximum 2147483647
    $wf = @{
        "3" = @{ class_type = "KSampler"; inputs = @{
            seed = $seed; steps = $Steps; cfg = 7.0; sampler_name = "euler"; scheduler = "normal";
            denoise = 1.0; model = @("4",0); positive = @("6",0); negative = @("7",0); latent_image = @("5",0)
        } }
        "4" = @{ class_type = "CheckpointLoaderSimple"; inputs = @{ ckpt_name = "sd_xl_base_1.0.safetensors" } }
        "5" = @{ class_type = "EmptyLatentImage"; inputs = @{ width = 1024; height = 1024; batch_size = 1 } }
        "6" = @{ class_type = "CLIPTextEncode"; inputs = @{ text = $prompt; clip = @("4",1) } }
        "7" = @{ class_type = "CLIPTextEncode"; inputs = @{ text = $neg;    clip = @("4",1) } }
        "8" = @{ class_type = "VAEDecode";       inputs = @{ samples = @("3",0); vae = @("4",2) } }
        "9" = @{ class_type = "SaveImage";       inputs = @{ filename_prefix = "ref_$($seed)"; images = @("8",0) } }
    }
    $body = @{ prompt = $wf; client_id = [Guid]::NewGuid().ToString() } | ConvertTo-Json -Depth 10 -Compress
    $resp = Invoke-RestMethod -Method Post -Uri "$ComfyHost/prompt" -Body $body -ContentType "application/json"
    return $resp.prompt_id
}

function Wait-And-Fetch($promptId, $outFile) {
    $deadline = (Get-Date).AddMinutes(8)
    while ((Get-Date) -lt $deadline) {
        Start-Sleep 5
        try {
            $hist = Invoke-RestMethod -Uri "$ComfyHost/history/$promptId"
        } catch { continue }
        if ($hist.PSObject.Properties.Name -contains $promptId) {
            $entry  = $hist.$promptId
            $status = $entry.status.status_str
            if ($status -eq "error") {
                $msgs = $entry.status.messages | ConvertTo-Json -Depth 6
                throw "ComfyUI returned error: $msgs"
            }
            if ($status -eq "success") {
                $imgs = $entry.outputs.'9'.images
                if (-not $imgs -or $imgs.Count -eq 0) { throw "no images in output" }
                $img = $imgs[0]
                $url = "$ComfyHost/view?filename=$($img.filename)&subfolder=$($img.subfolder)&type=$($img.type)"
                Invoke-WebRequest -Uri $url -OutFile $outFile -UseBasicParsing
                return $true
            }
        }
    }
    throw "Timeout waiting for prompt $promptId"
}

# Verify ComfyUI reachable
try {
    $null = Invoke-RestMethod -Uri "$ComfyHost/system_stats"
} catch {
    throw "ComfyUI not reachable at $ComfyHost. Bring up the comfyui container first."
}

$tmpDir = Join-Path $env:TEMP "bharat-refs"
if (-not (Test-Path $tmpDir)) { New-Item -ItemType Directory -Path $tmpDir -Force | Out-Null }

foreach ($c in $characters) {
    Write-Host ""
    Write-Host ("[gen] {0,-10}" -f $c.id) -ForegroundColor Cyan
    $local = Join-Path $tmpDir "$($c.id).png"
    $pid_  = Submit-Workflow -prompt $c.prompt -neg $c.neg
    Write-Host ("       prompt_id={0}" -f $pid_) -ForegroundColor DarkCyan
    Wait-And-Fetch -promptId $pid_ -outFile $local | Out-Null
    Write-Host ("       saved {0,8:N0} bytes -> {1}" -f (Get-Item $local).Length, $local) -ForegroundColor Green
    docker cp $local "${Container}:/app/media/firstmovie/refs/$($c.id).png" | Out-Null
    Write-Host ("       installed into ${Container}:/app/media/firstmovie/refs/$($c.id).png") -ForegroundColor Green
}

Write-Host ""
docker exec $Container ls -la /app/media/firstmovie/refs/
