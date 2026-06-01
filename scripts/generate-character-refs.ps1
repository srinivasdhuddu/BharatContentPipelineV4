# Cinema OS A.3 (KAN-10) — Multi-angle reference generator.
#
# For each character in the bible, calls AssetFactoryService
# POST /api/character/generate 8 times (one per camera angle), each with a
# distinct seed and an extraPositivePrompt fragment. The first call has no
# referenceImagePath (cold start). Subsequent calls feed the first image back
# as referenceImagePath so IPAdapter-FaceID locks identity across all 8 angles.
#
# Usage (after `docker compose up assetfactoryservice comfyui`):
#   .\scripts\generate-character-refs.ps1
#   .\scripts\generate-character-refs.ps1 -BaseUrl http://localhost:5010 -Only krishna,arjuna -Lora ravi_varma.safetensors

[CmdletBinding()]
param(
    [string]$BaseUrl    = "http://localhost:5010",
    [string]$BibleRoot  = "C:\BharatPipeline\assets",
    [string]$Lora       = "ravi_varma.safetensors",
    [string]$VisualArtStyle = "raja ravi varma painterly oil",
    [string[]]$Only     = @(),
    [int]$BaseSeed      = 17041947,
    [int]$TimeoutSec    = 600
)

$ErrorActionPreference = "Stop"

$angles = @(
    @{ key="front";              prompt="head-on front view, three-quarter chest framing" }
    @{ key="threequarter_left";  prompt="three-quarter view facing slightly left, soft key light" }
    @{ key="threequarter_right"; prompt="three-quarter view facing slightly right, soft key light" }
    @{ key="profile_left";       prompt="strict left profile, classical bust composition" }
    @{ key="profile_right";      prompt="strict right profile, classical bust composition" }
    @{ key="upward";             prompt="low angle looking up, heroic framing" }
    @{ key="downward";           prompt="high angle looking down, contemplative" }
    @{ key="full_body";          prompt="full body composition, symbolic stance" }
)

$biblePath = Join-Path $BibleRoot "bible.json"
if (-not (Test-Path $biblePath)) {
    throw "Character bible not found at $biblePath. Run scripts\seed-character-bible.ps1 first."
}
$bible = Get-Content $biblePath -Raw | ConvertFrom-Json

$targets = $bible.characters
if ($Only.Count -gt 0) {
    $targets = $targets | Where-Object { $Only -contains $_.id }
}

$totalOk = 0
$totalFail = 0

foreach ($c in $targets) {
    Write-Host ""
    Write-Host ("=== {0} ({1}) ===" -f $c.name, $c.id) -ForegroundColor Cyan

    $charSeed = $BaseSeed + (Get-Random -Minimum 1 -Maximum 999999)
    $previousImagePath = $null

    for ($i = 0; $i -lt $angles.Count; $i++) {
        $a = $angles[$i]
        $body = @{
            characterId          = $c.id
            name                 = $c.name
            physicalDescription  = $c.physicalDescription
            clothing             = $c.clothing
            distinctiveFeatures  = $c.distinctiveFeatures
            visualArtStyle       = $VisualArtStyle
            loraFileName         = $Lora
            seed                 = $charSeed + $i
            extraPositivePrompt  = $a.prompt
        }
        if ($previousImagePath) { $body.referenceImagePath = $previousImagePath }

        $json = $body | ConvertTo-Json -Depth 4 -Compress
        try {
            $resp = Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/character/generate" `
                -ContentType "application/json" -Body $json -TimeoutSec $TimeoutSec
            $local = $resp.localFilePath
            Write-Host ("  [ok]   {0,-20} -> {1}" -f $a.key, $local) -ForegroundColor Green
            if (-not $previousImagePath) { $previousImagePath = $local }   # lock identity from angle #0
            $totalOk++
        }
        catch {
            Write-Warning ("  [fail] {0,-20} {1}" -f $a.key, $_.Exception.Message)
            $totalFail++
        }
    }
}

Write-Host ""
Write-Host ("Done. ok={0} fail={1}" -f $totalOk, $totalFail) -ForegroundColor Yellow
if ($totalFail -gt 0) { exit 1 }
