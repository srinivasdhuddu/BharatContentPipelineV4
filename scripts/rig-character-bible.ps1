# Cinema OS A.5 (KAN-8) — bulk-rig the character bible via RiggingService.
#
# Prerequisites (one-time, on the host machine):
#   1. Auto-Rig Pro purchased and four zips placed into:
#        C:\BharatPipeline\blender_addons\
#          auto_rig_pro_*.zip      (paid)
#          rig_tools_*.zip         (paid)
#          AI_linux_*.zip          (paid — Linux build, container is Linux)
#          proxy_picker_*.zip      (free with bundle, optional)
#   2. Character meshes placed into:
#        C:\BharatPipeline\assets\characters\{characterId}\mesh.fbx   (or .obj/.glb)
#   3. Mixamo starter animations exported as FBX (no skin, In Place where applicable):
#        C:\BharatPipeline\assets\animations\mixamo\
#          idle.fbx walk.fbx talk_gesture.fbx bow.fbx raise_hand.fbx kneel.fbx
#   4. `docker compose up -d riggingservice` and wait for /healthz to report addons present.
#
# Output:
#   C:\BharatPipeline\assets\rigs\{characterId}\{characterId}.rigged.blend
#   C:\BharatPipeline\assets\animations\{characterId}\{characterId}.{animId}.blend
#
# Idempotent: skips characters/animations that are already on disk unless -Force is supplied.

[CmdletBinding()]
param(
    [string] $RiggingServiceUrl = "http://localhost:5026",
    [string] $BiblePath          = "C:\BharatPipeline\assets\bible.json",
    [string] $MixamoDir          = "C:\BharatPipeline\assets\animations\mixamo",
    [string] $CharactersDir      = "C:\BharatPipeline\assets\characters",
    [string[]] $StarterAnimations = @("idle","walk","talk_gesture","bow","raise_hand","kneel"),
    [switch] $Force
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

function Invoke-Json {
    param([string]$Method, [string]$Url, [object]$Body, [int]$TimeoutSec = 1200)
    $json = if ($Body) { $Body | ConvertTo-Json -Depth 8 } else { $null }
    Invoke-RestMethod -Method $Method -Uri $Url -Body $json -ContentType "application/json" -TimeoutSec $TimeoutSec
}

Write-Host "==> Pinging RiggingService at $RiggingServiceUrl ..." -ForegroundColor Cyan
$health = Invoke-Json GET "$RiggingServiceUrl/healthz"
Write-Host ($health | ConvertTo-Json -Depth 5)
if (-not $health.blender) { throw "Blender not detected inside RiggingService container." }
if (($health.addonsZips).Count -lt 3) {
    throw "RiggingService sees <3 addon zips. Place ARP zips in C:\BharatPipeline\blender_addons\ and restart the container."
}

if (-not (Test-Path $BiblePath)) { throw "bible.json not found at $BiblePath. Run scripts\seed-character-bible.ps1 first." }
$bible = Get-Content $BiblePath -Raw | ConvertFrom-Json

# Container-side path translation: host C:\BharatPipeline\assets\... -> /app/media/...
function To-ContainerPath([string]$hostPath) {
    $p = $hostPath -replace '\\','/'
    $p = $p -replace '^[A-Za-z]:/BharatPipeline/assets', '/app/media'
    return $p
}

$characters = $bible.characters
if (-not $characters) { throw "bible.json has no .characters array." }
Write-Host "==> $($characters.Count) characters in bible." -ForegroundColor Cyan

foreach ($ch in $characters) {
    $id = $ch.id
    Write-Host ""
    Write-Host "─── $id ($($ch.displayName)) ──────────────────────────────────────" -ForegroundColor Yellow

    # 1. Locate the source mesh.
    $meshHost = Get-ChildItem -Path (Join-Path $CharactersDir $id) -Include "mesh.fbx","mesh.obj","mesh.glb" -Recurse -ErrorAction SilentlyContinue |
                Select-Object -First 1
    if (-not $meshHost) {
        Write-Warning "  no mesh.{fbx,obj,glb} for $id; skipping."
        continue
    }
    $meshContainer = To-ContainerPath $meshHost.FullName

    # 2. Auto-rig if not present.
    $rigHost      = "C:\BharatPipeline\assets\rigs\$id\$id.rigged.blend"
    $rigContainer = To-ContainerPath $rigHost
    if ((Test-Path $rigHost) -and -not $Force) {
        Write-Host "  rig exists, skipping auto-rig: $rigHost" -ForegroundColor DarkGray
    } else {
        Write-Host "  POST /rig/auto-rig  mesh=$meshContainer" -ForegroundColor Green
        $resp = Invoke-Json POST "$RiggingServiceUrl/rig/auto-rig" @{
            meshPath    = $meshContainer
            characterId = $id
            isHumanoid  = ($ch.isHumanoid -ne $false)
        }
        Write-Host "    -> $($resp.riggedBlendPath)  ($([math]::Round($resp.durationSec,1))s)"
    }

    # 3. Retarget every starter animation.
    foreach ($anim in $StarterAnimations) {
        $animFbxHost = Join-Path $MixamoDir "$anim.fbx"
        if (-not (Test-Path $animFbxHost)) {
            Write-Warning "    mixamo fbx missing: $animFbxHost"
            continue
        }
        $animOutHost = "C:\BharatPipeline\assets\animations\$id\$id.$anim.blend"
        if ((Test-Path $animOutHost) -and -not $Force) {
            Write-Host "    [$anim] exists, skip" -ForegroundColor DarkGray
            continue
        }
        Write-Host "    POST /rig/retarget  $anim" -ForegroundColor Green
        $resp = Invoke-Json POST "$RiggingServiceUrl/rig/retarget" @{
            riggedBlendPath = $rigContainer
            mixamoFbxPath   = (To-ContainerPath $animFbxHost)
            animationId     = $anim
            characterId     = $id
        }
        Write-Host "    -> $($resp.animatedBlendPath)  ($([math]::Round($resp.durationSec,1))s)"
    }
}

Write-Host ""
Write-Host "==> Bulk rig complete." -ForegroundColor Cyan
Write-Host "    Inspect any output:  blender C:\BharatPipeline\assets\animations\krishna\krishna.idle.blend"
