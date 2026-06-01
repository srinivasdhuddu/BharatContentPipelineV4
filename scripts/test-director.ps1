# Cinema OS Phase X / A.8 KAN-14 acceptance test
# Verifies determinism: same beats -> byte-identical ShotPlan -> matching cognitiveBundleHash.

[CmdletBinding()]
param(
    [string]$AnalyzerUrl = 'http://localhost:5030',
    [string]$DirectorUrl = 'http://localhost:5031'
)

$ErrorActionPreference = 'Stop'

function Invoke-Json {
    param([string]$Method, [string]$Url, $Body)
    $json = $Body | ConvertTo-Json -Depth 12 -Compress
    return Invoke-RestMethod -Method $Method -Uri $Url -ContentType 'application/json' -Body $json
}

# --- Fixture: Krishna/Arjuna scene from the Gita ---
$beats = @(
    @{ id='b1'; sceneId='s1'; kind='establishing'; emotion='awe'; durationSec=4.5; characters=@(); environmentId='kurukshetra_dawn'; visualDescription='vast battlefield at dawn' },
    @{ id='b2'; sceneId='s1'; kind='dialogue'; emotion='doubt'; durationSec=6.0; speaker='arjuna'; characters=@('arjuna'); dialogueText='I cannot fight my own kin.' },
    @{ id='b3'; sceneId='s1'; kind='dialogue'; emotion='devotional'; durationSec=7.5; speaker='krishna'; characters=@('krishna'); dialogueText='Action without attachment is dharma.' },
    @{ id='b4'; sceneId='s2'; kind='action'; emotion='epic'; durationSec=8.0; characters=@('krishna','arjuna'); actionDescription='chariot wheels lift dust' },
    @{ id='b5'; sceneId='s2'; kind='revelation'; emotion='revelation'; durationSec=5.0; characters=@('arjuna'); visualDescription='the cosmic form unfolds' },
    @{ id='b6'; sceneId='s2'; kind='transition'; emotion='calm'; durationSec=1.0; characters=@(); visualDescription='fade to white' }
)

Write-Host '==> Analyzer health' -ForegroundColor Cyan
Invoke-RestMethod -Uri "$AnalyzerUrl/api/analyzer/health" | Format-List

Write-Host '==> Director health' -ForegroundColor Cyan
Invoke-RestMethod -Uri "$DirectorUrl/api/director/health" | Format-List

Write-Host '==> Analyzer /analyze' -ForegroundColor Cyan
$analysis = Invoke-Json -Method Post -Url "$AnalyzerUrl/api/analyzer/analyze" -Body @{ scriptId='gita_test'; beats=$beats }
$an = $analysis.analysis
Write-Host ("    totalBeats={0} totalScenes={1} duration={2}s dialogueRatio={3:N2}" -f $an.totalBeats, $an.totalScenes, $an.totalDurationSec, $an.dialogueRatio)
Write-Host ("    speakers: " + (($an.speakerBalance | ForEach-Object { '{0}={1:N2}' -f $_.speaker, $_.share }) -join ', '))
Write-Host ("    pacing scenes: " + (($an.pacing | ForEach-Object { '{0}({1}b/{2}s)' -f $_.sceneId, $_.beatCount, $_.durationSec }) -join ', '))

Write-Host '==> Director /plan x2 (determinism check)' -ForegroundColor Cyan
$req = @{ scriptId='gita_test'; beats=$beats; analysis=$an }
$plan1 = (Invoke-Json -Method Post -Url "$DirectorUrl/api/director/plan" -Body $req).plan
$plan2 = (Invoke-Json -Method Post -Url "$DirectorUrl/api/director/plan" -Body $req).plan

Write-Host ("    plan1.hash = {0}" -f $plan1.cognitiveBundleHash)
Write-Host ("    plan2.hash = {0}" -f $plan2.cognitiveBundleHash)
if ($plan1.cognitiveBundleHash -ne $plan2.cognitiveBundleHash) {
    throw "Determinism FAILED: hashes differ between identical requests."
}
Write-Host '    PASS — identical hashes.' -ForegroundColor Green

Write-Host '==> Engine routing per beat:' -ForegroundColor Cyan
$plan1.shots | ForEach-Object {
    Write-Host ("    [{0}] beat={1} kind={2,-12} -> engine={3,-22} shot={4,-15} lens={5,-14} cam={6,-10} bgm={7}" -f
        $_.index, $_.beatId, ($beats[$_.index].kind), $_.engine, $_.shot, $_.lens, $_.camera, $_.bgmMood)
}

# Acceptance: dialogue->TalkingCharacter, action->Cinematic3D, revelation->Parallax2_5D push-in
$expect = @{ b2='TalkingCharacter2D'; b3='TalkingCharacter3D'; b4='Cinematic3D'; b5='Parallax2_5D'; b1='Parallax2_5D'; b6='Slideshow' }
$ok = $true
foreach ($s in $plan1.shots) {
    $exp = $expect[$s.beatId]
    if ($exp -and $s.engine -ne $exp) {
        Write-Host ("    MISMATCH on {0}: expected {1}, got {2}" -f $s.beatId, $exp, $s.engine) -ForegroundColor Red
        $ok = $false
    }
}
if (-not $ok) { throw 'Beat semantics gate FAILED.' }
Write-Host '    PASS — beat semantics honoured.' -ForegroundColor Green

# Per-shot override sanity
Write-Host '==> Director /plan with override (b4 -> Slideshow)' -ForegroundColor Cyan
$req2 = @{ scriptId='gita_test'; beats=$beats; analysis=$an; overrides=@{ b4='Slideshow' } }
$plan3 = (Invoke-Json -Method Post -Url "$DirectorUrl/api/director/plan" -Body $req2).plan
$b4shot = $plan3.shots | Where-Object { $_.beatId -eq 'b4' }
if ($b4shot.engine -ne 'Slideshow') { throw "Override FAILED: b4 engine = $($b4shot.engine)" }
if ($plan3.cognitiveBundleHash -eq $plan1.cognitiveBundleHash) { throw 'Override should change hash but did not.' }
Write-Host '    PASS — override applied, hash changed.' -ForegroundColor Green

Write-Host ''
Write-Host 'A.8 KAN-14 acceptance: GREEN' -ForegroundColor Green
