#requires -Version 5.1
<#
  Cinema OS Phase X · M.1 KAN-9 — First Real Movie operator script.

  End-to-end runner for the 12-point Definition of Done. The render itself
  (Cinema X tier — 5-min Krishna/Arjuna mythology dialogue) is heavy, GPU-
  bound, and operator-driven; this script orchestrates the steps you do
  *outside* the render, fails loudly if anything is missing, and writes a
  human-readable verdict at the end.

  Steps:
    1. Hit /api/firstmovie/produce  -> manifest.json      (KAN-9 #5,#6 inputs)
    2. Hit /api/firstmovie/render   -> mp4 + manifest update (KAN-17 finale).
       Drives voice -> keyframe -> animator -> IR -> render end-to-end.
    3. Hit /api/firstmovie/verify   -> acceptance.json    (KAN-9 #1..#8)
    4. Watch the mp4. POST /api/firstmovie/manual-accept -> KAN-9 #9.

  Usage:
    .\produce-first-movie.ps1                          # step 1 only
    .\produce-first-movie.ps1 -Render                  # step 2 (KAN-17 finale)
    .\produce-first-movie.ps1 -Render -ForceRebuild    # step 2, ignore cached assets
    .\produce-first-movie.ps1 -Verify -VideoPath ...   # step 3
    .\produce-first-movie.ps1 -Verify -VideoPath ... -RerunVideoPath ...  # +#6
    .\produce-first-movie.ps1 -ManualAccept -Operator brother -Confirmed  # step 4
#>

[CmdletBinding()]
param(
    [string]$Gateway = "http://localhost:5000",
    [string]$RenderTier = "CinemaX",

    [switch]$Render,
    [switch]$ForceRebuild,
    [string]$OutputFileName,
    [int]$RenderTimeoutSec = 7200,

    [switch]$Verify,
    [string]$VideoPath,
    [string]$RerunVideoPath,
    [string]$VoiceTrackPath,
    [double]$RenderElapsedMin = 0,
    [int]$PaidApiCallCount = 0,
    [double]$KrishnaFaceSimilarity = 0,
    [double]$MaxLipSyncDriftMs = 0,

    [switch]$ManualAccept,
    [string]$Operator,
    [switch]$Confirmed,
    [string]$Comment = ""
)

$ErrorActionPreference = "Stop"

function Step($title) { Write-Host "`n=== $title ===" -ForegroundColor Cyan }
function Ok($m)   { Write-Host "  OK   $m" -ForegroundColor Green }
function Fail($m) { Write-Host "  FAIL $m" -ForegroundColor Red }
function Info($m) { Write-Host "  --   $m" -ForegroundColor Gray }

if (-not $Verify -and -not $ManualAccept -and -not $Render) {
    Step "1. Produce ShotPlan + manifest"
    $body = @{
        genre             = "LongFormMythologyDialogue"
        targetDurationSec = 300
        renderTier        = $RenderTier
        seed              = 1741
    } | ConvertTo-Json -Depth 4

    $resp = Invoke-RestMethod -Method Post -Uri "$Gateway/api/firstmovie/produce" -Body $body -ContentType "application/json"
    $manifest = $resp.manifest
    Ok "scriptId           = $($manifest.scriptId)"
    Ok "planId             = $($manifest.planId)"
    Ok "cognitiveBundleHash= $($manifest.cognitiveBundleHash)"
    Ok "shots              = $($manifest.shotCount)"
    Ok "totalDurationSec   = $($manifest.totalDurationSec)"
    Info "manifest path      = $($resp.manifestPath)"

    Write-Host ""
    Write-Host "Next:" -ForegroundColor Yellow
    Write-Host "  - Run with -Render to drive the KAN-17 finale (voice -> keyframe -> animator -> render)."
    Write-Host "  - Capture renderElapsedMin, paidApiCallCount, krishnaFaceSimilarity, maxLipSyncDriftMs."
    Write-Host "  - Then run with -Verify."
    return
}

if ($Render) {
    Step "2. Render finale (KAN-17 -> /api/firstmovie/render)"
    $body = @{ forceRebuild = [bool]$ForceRebuild }
    if ($OutputFileName) { $body.outputFileName = $OutputFileName }
    $bodyJson = $body | ConvertTo-Json -Depth 4

    Info "POST $Gateway/api/firstmovie/render (timeout ${RenderTimeoutSec}s)"
    Info "Driving voice -> keyframe -> animator -> IR -> render. This is GPU-bound."
    try {
        $result = Invoke-RestMethod `
            -Method Post `
            -Uri "$Gateway/api/firstmovie/render" `
            -Body $bodyJson `
            -ContentType "application/json" `
            -TimeoutSec $RenderTimeoutSec
    }
    catch {
        Fail "render call failed: $($_.Exception.Message)"
        if ($_.ErrorDetails -and $_.ErrorDetails.Message) {
            Write-Host $_.ErrorDetails.Message -ForegroundColor DarkRed
        }
        throw
    }

    if ($result.success -eq $true) {
        Ok "render succeeded"
        Ok "videoPath        = $($result.videoPath)"
        Ok "videoSha256      = $($result.videoSha256)"
        Ok "renderElapsedSec = $([math]::Round([double]$result.renderElapsedSec, 2))"
        Info "manifestPath     = $($result.manifestPath)"
        Write-Host ""
        Write-Host "Next:" -ForegroundColor Yellow
        Write-Host "  - Re-run with -Render to produce a second mp4 for byte-identical check (DoD #6)."
        Write-Host "  - Then -Verify -VideoPath '$($result.videoPath)' -RerunVideoPath <second.mp4>."
    }
    else {
        Fail "render failed at stage='$($result.failureStage)'"
        Fail "detail: $($result.failureDetail)"
        Info "manifestPath = $($result.manifestPath)"
        throw "FirstMovieRenderer reported failure."
    }
    return
}

if ($Verify) {
    if (-not $VideoPath) { throw "-VideoPath is required for -Verify." }
    if (-not (Test-Path $VideoPath)) { throw "VideoPath not found: $VideoPath" }

    Step "3. Verify against 12-point DoD"
    $body = @{
        videoPath              = $VideoPath
        rerunVideoPath         = $RerunVideoPath
        scriptId               = "firstmovie_krishna_arjuna_v1"
        expectedDurationSec    = 300
        voiceTrackPath         = $VoiceTrackPath
        renderElapsedMin       = $RenderElapsedMin
        paidApiCallCount       = $PaidApiCallCount
        krishnaFaceSimilarity  = $KrishnaFaceSimilarity
        maxLipSyncDriftMs      = $MaxLipSyncDriftMs
    } | ConvertTo-Json -Depth 4

    $report = Invoke-RestMethod -Method Post -Uri "$Gateway/api/firstmovie/verify" -Body $body -ContentType "application/json"

    Step "Acceptance report ($($report.automaticPassed)/$($report.automaticTotal) automatic, $($report.manualPending) pending)"
    foreach ($c in $report.checks) {
        $glyph = switch ($c.passed) { $true {"PASS"} $false {"FAIL"} default {"PEND"} }
        $color = switch ($c.passed) { $true {"Green"} $false {"Red"} default {"Yellow"} }
        Write-Host ("  [{0}] {1,-4} {2}: expected={3}; observed={4}" -f $c.id, $glyph, $c.title, $c.expected, $c.observed) -ForegroundColor $color
        if ($c.note) { Write-Host "         note: $($c.note)" -ForegroundColor DarkGray }
    }
    Write-Host ""
    if ($report.allPassed) {
        Write-Host "All 12 checks GREEN." -ForegroundColor Green
    } else {
        Write-Host "DoD not yet fully green. See pending/failed rows." -ForegroundColor Yellow
    }
    return
}

if ($ManualAccept) {
    if (-not $Operator) { throw "-Operator is required for -ManualAccept." }

    Step "4. Manual user-watch acceptance (#9)"
    $body = @{
        operator  = $Operator
        confirmed = [bool]$Confirmed
        comment   = $Comment
    } | ConvertTo-Json
    $report = Invoke-RestMethod -Method Post -Uri "$Gateway/api/firstmovie/manual-accept" -Body $body -ContentType "application/json"

    $check9 = $report.checks | Where-Object { $_.id -eq "#9" }
    if ($check9.passed -eq $true) {
        Ok "User-watch acceptance recorded by $Operator."
    } else {
        Fail "User-watch acceptance recorded as REJECTED by $Operator. ($($check9.note))"
    }
    if ($report.allPassed) {
        Write-Host "12-point DoD: ALL GREEN." -ForegroundColor Green
    } else {
        Write-Host "12-point DoD: NOT yet green ($($report.automaticPassed)/$($report.automaticTotal) automatic, $($report.manualPending) pending)." -ForegroundColor Yellow
    }
}
