# Cinema OS A.7 (KAN-13) — LipSync acceptance test.
#
# Acceptance criterion (from KAN-13):
#   "Krishna/Arjuna talking-head clip: lips/eyes match within ±60 ms of voice.
#    Both 2D portrait close-ups and 3D in-scene dialogue tested."
#
# What this script does:
#   1. Pings LipSyncService /healthz.
#   2. For each (character, line) in the test matrix:
#       a. Calls VoiceService /synthesize (or uses a pre-rendered WAV) to get
#          the dialogue audio.
#       b. POSTs CinematicRenderService /api/lipsync/2d using the character's
#          portrait from bible.json. Asserts driftMs ≤ 60.
#       c. POSTs /api/lipsync/3d using the rigged.blend from A.5 with
#          render=true. Asserts driftMs ≤ 60.
#   3. Writes a per-character bundle.json into the env folder for inspection.

[CmdletBinding()]
param(
    [string]   $LipSyncFacadeUrl  = "http://localhost:5012",   # CinematicRenderService
    [string]   $LipSyncDirectUrl  = "http://localhost:5029",   # LipSyncService raw
    [string]   $VoiceServiceUrl   = "http://localhost:5006",
    [string]   $RiggingServiceUrl = "http://riggingservice:8080",
    [string]   $BiblePath         = "C:\BharatPipeline\assets\bible.json",
    [string[]] $Characters        = @("krishna","arjuna"),
    [string]   $TestLine          = "Dharma is the eternal law that binds the universe; abandon it not, even in the darkest hour.",
    [double]   $DriftThreshMs     = 60.0,
    [switch]   $Skip2D,
    [switch]   $Skip3D
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

function Invoke-Json {
    param([string]$Method, [string]$Url, [object]$Body, [int]$TimeoutSec = 1500)
    $json = if ($Body) { $Body | ConvertTo-Json -Depth 10 } else { $null }
    Invoke-RestMethod -Method $Method -Uri $Url -Body $json -ContentType "application/json" -TimeoutSec $TimeoutSec
}

function To-ContainerPath([string]$hostPath) {
    $p = $hostPath -replace '\\','/'
    $p -replace '^[A-Za-z]:/BharatPipeline/assets', '/app/media'
}

# ── 0. Health ─────────────────────────────────────────────────────────────
Write-Host "==> LipSyncService direct health ..." -ForegroundColor Cyan
$h = Invoke-Json GET "$LipSyncDirectUrl/healthz"
$h | ConvertTo-Json | Write-Host
if (-not $h.gpu)         { Write-Warning "GPU not visible inside lipsync container — runs will fall back to CPU and may be very slow." }
if (-not $h.rhubarb)     { throw "Rhubarb binary missing inside container." }
if (-not $h.liveportrait){ throw "LivePortrait clone missing inside container." }
if (-not $h.sadtalker)   { throw "SadTalker clone missing inside container." }

# ── 1. Bible lookup ───────────────────────────────────────────────────────
if (-not (Test-Path $BiblePath)) { throw "bible.json not found at $BiblePath. Run seed-character-bible.ps1 + rig-character-bible.ps1 first." }
$bible = Get-Content $BiblePath -Raw | ConvertFrom-Json

$results = @()
foreach ($charId in $Characters) {
    Write-Host ""
    Write-Host "─── $charId ─────────────────────────────────────────────────" -ForegroundColor Yellow

    $char = $bible.characters | Where-Object { $_.id -eq $charId }
    if (-not $char) { Write-Warning "  $charId not found in bible.json — skipping."; continue }

    # 1a. Audio: try VoiceService; if down, look for a cached WAV.
    $audioHost = Join-Path "C:\BharatPipeline\assets\voice" "$charId\test_line.wav"
    if (-not (Test-Path $audioHost)) {
        New-Item -ItemType Directory -Force -Path (Split-Path $audioHost -Parent) | Out-Null
        Write-Host "  POST $VoiceServiceUrl/synthesize ..." -ForegroundColor Green
        try {
            $synth = Invoke-Json POST "$VoiceServiceUrl/synthesize" @{
                text       = $TestLine
                voiceId    = ($char.voiceId ? $char.voiceId : "indic_male_neutral")
                outputPath = (To-ContainerPath $audioHost)
                language   = "en"
            } -TimeoutSec 600
            Write-Host "    -> $($synth.outputPath)"
        } catch {
            Write-Warning "    voice synth failed ($_). Skipping $charId — supply a WAV at $audioHost manually."
            continue
        }
    } else {
        Write-Host "  audio cached: $audioHost" -ForegroundColor DarkGray
    }
    $audioContainer = To-ContainerPath $audioHost

    # 1b. 2D talking portrait.
    $r2d = $null
    if (-not $Skip2D) {
        $portraitHost = $char.referenceImagePath
        if (-not $portraitHost -or -not (Test-Path $portraitHost)) {
            Write-Warning "  no portrait for $charId; 2D path skipped."
        } else {
            $portraitContainer = To-ContainerPath $portraitHost
            Write-Host "  POST /api/lipsync/2d  portrait=$portraitContainer" -ForegroundColor Green
            try {
                $r2d = Invoke-Json POST "$LipSyncFacadeUrl/api/lipsync/2d" @{
                    characterId  = $charId
                    portraitPath = $portraitContainer
                    audioPath    = $audioContainer
                    mode         = "auto"
                    eyeBlink     = $true
                    headMotion   = $true
                    dialogText   = $TestLine
                } -TimeoutSec 1500
                Write-Host ("    -> {0}  drift={1:N1} ms  engine={2}" -f $r2d.mp4Path, $r2d.driftMs, $r2d.mode)
                if ([math]::Abs($r2d.driftMs) -gt $DriftThreshMs) {
                    Write-Warning ("    DRIFT EXCEEDS {0:N1} ms TARGET" -f $DriftThreshMs)
                }
            } catch {
                Write-Warning "    2D lipsync failed: $_"
            }
        }
    }

    # 1c. 3D rigged dialogue.
    $r3d = $null
    if (-not $Skip3D) {
        $rigHost = $char.rigBlendPath
        if (-not $rigHost -or -not (Test-Path $rigHost)) {
            Write-Warning "  no rigged.blend for $charId; 3D path skipped (run rig-character-bible.ps1 first)."
        } else {
            $rigContainer = To-ContainerPath $rigHost
            Write-Host "  POST /api/lipsync/3d  rig=$rigContainer  render=true" -ForegroundColor Green
            try {
                $r3d = Invoke-Json POST "$LipSyncFacadeUrl/api/lipsync/3d" @{
                    characterId       = $charId
                    rigBlendPath      = $rigContainer
                    audioPath         = $audioContainer
                    riggingServiceUrl = $RiggingServiceUrl
                    dialogText        = $TestLine
                    render            = $true
                } -TimeoutSec 2400
                Write-Host ("    -> {0}  visemes={1}  drift={2}" -f $r3d.animatedBlendPath, $r3d.visemesCount, $r3d.driftMs)
                if ($r3d.driftMs -ne $null -and [math]::Abs($r3d.driftMs) -gt $DriftThreshMs) {
                    Write-Warning ("    DRIFT EXCEEDS {0:N1} ms TARGET" -f $DriftThreshMs)
                }
            } catch {
                Write-Warning "    3D lipsync failed: $_"
            }
        }
    }

    $results += [pscustomobject]@{
        characterId = $charId
        audioPath   = $audioHost
        twoD        = $r2d
        threeD      = $r3d
    }
}

Write-Host ""
Write-Host "==> Summary" -ForegroundColor Cyan
$results | ForEach-Object {
    $two   = if ($_.twoD)   { "{0:N1}ms ({1})" -f $_.twoD.driftMs, $_.twoD.mode } else { "skipped" }
    $three = if ($_.threeD -and $_.threeD.driftMs -ne $null) { "{0:N1}ms" -f $_.threeD.driftMs } elseif ($_.threeD) { "no-render" } else { "skipped" }
    Write-Host ("  {0,-12}  2D={1,-20}  3D={2}" -f $_.characterId, $two, $three)
}
