# P1.6.1 — Apply [Authorize(Roles = ...)] to every prod controller.
# Replaces the bare [Authorize] from P1.6 with a role-aware variant.
# Reason-trace Ns: cinema.prelaunch.auth.
# Run from repo root: pwsh ./tools/apply-controller-roles.ps1

$ErrorActionPreference = 'Stop'

# Map: relative path -> BharatRoles.<Tier> constant name.
# Locked classification (audit 2026-05-14, brother free-hand):
#   Viewer   = read-only stats/receipts/manifest views
#   Reviewer = moderation / approval
#   Editor   = content authoring / asset+scene mutation / per-job intel
#   Operator = pipeline run / orchestration / publish / render queue
#   Admin    = privacy / provenance internals / CIL bus / cost / RUM / multiverse
$map = @{
    # ----- Viewer (4) -----
    'src/AssetIntelligenceService/Controllers/AssetManifestsController.cs'   = 'ViewerOrAbove'
    'src/OrchestratorService/Controllers/StatsController.cs'                 = 'ViewerOrAbove'
    'src/OrchestratorService/Controllers/ReceiptsController.cs'              = 'ViewerOrAbove'
    'src/OrchestratorService/Controllers/ReceiptsHubController.cs'           = 'ViewerOrAbove'

    # ----- Reviewer (2) -----
    'src/ContentService/Controllers/ReviewController.cs'                     = 'ReviewerOrAbove'
    'src/OrchestratorService/Controllers/ApprovalController.cs'              = 'ReviewerOrAbove'

    # ----- Editor (37) -----
    'src/AssetFactoryService/Controllers/AssetController.cs'                 = 'EditorOrAbove'
    'src/AssetFactoryService/Controllers/CharacterFactoryController.cs'      = 'EditorOrAbove'
    'src/AssetFactoryService/Controllers/CharacterImageController.cs'        = 'EditorOrAbove'
    'src/AssetFactoryService/Controllers/EnvironmentMatteController.cs'      = 'EditorOrAbove'
    'src/AssetFactoryService/Controllers/FactoryController.cs'               = 'EditorOrAbove'
    'src/AssetFactoryService/Controllers/FirstMovieKeyframeController.cs'    = 'EditorOrAbove'
    'src/AssetFactoryService/Controllers/SceneImageController.cs'            = 'EditorOrAbove'
    'src/AssetFactoryService/Controllers/ThumbnailController.cs'             = 'EditorOrAbove'
    'src/BgmService/Controllers/BgmSelectController.cs'                      = 'EditorOrAbove'
    'src/BgmService/Controllers/MediaFileController.cs'                      = 'EditorOrAbove'
    'src/CinematicRenderService/Controllers/LipSyncController.cs'            = 'EditorOrAbove'
    'src/CinematicRenderService/Controllers/RenderController.cs'             = 'EditorOrAbove'
    'src/ContentService/Controllers/ContentController.cs'                    = 'EditorOrAbove'
    'src/IntelligenceService/Controllers/AudienceTracesController.cs'        = 'EditorOrAbove'
    'src/IntelligenceService/Controllers/CausalEdgesController.cs'           = 'EditorOrAbove'
    'src/IntelligenceService/Controllers/FrontierReplayController.cs'        = 'EditorOrAbove'
    'src/IntelligenceService/Controllers/IntentConstraintsController.cs'     = 'EditorOrAbove'
    'src/IntelligenceService/Controllers/MeasuredArtifactScoresController.cs'= 'EditorOrAbove'
    'src/IntelligenceService/Controllers/MemoryThreadsController.cs'         = 'EditorOrAbove'
    'src/IntelligenceService/Controllers/NarrativeMutationsController.cs'    = 'EditorOrAbove'
    'src/IntelligenceService/Controllers/NarrativePlansController.cs'        = 'EditorOrAbove'
    'src/LabService/Controllers/AssetLibraryController.cs'                   = 'EditorOrAbove'
    'src/LabService/Controllers/SceneEditorController.cs'                    = 'EditorOrAbove'
    'src/MotionDirectorService/Controllers/DirectorController.cs'            = 'EditorOrAbove'
    'src/NarrativeService/Controllers/AudienceTracesController.cs'           = 'EditorOrAbove'
    'src/NarrativeService/Controllers/MultiverseDiagnosticsController.cs'    = 'EditorOrAbove'
    'src/SceneIntelligenceService/Controllers/IntelController.cs'            = 'EditorOrAbove'
    'src/ScriptAnalyzerService/Controllers/AnalyzerController.cs'            = 'EditorOrAbove'
    'src/ScriptService/Controllers/ScriptController.cs'                      = 'EditorOrAbove'
    'src/StyleService/Controllers/StyleController.cs'                        = 'EditorOrAbove'
    'src/TimelineService/Controllers/TimelineController.cs'                  = 'EditorOrAbove'
    'src/TranslationService/Controllers/TranslationController.cs'            = 'EditorOrAbove'
    'src/ValidationService/Controllers/ValidationController.cs'              = 'EditorOrAbove'
    'src/VoiceService/Controllers/FirstMovieVoiceController.cs'              = 'EditorOrAbove'
    'src/VoiceService/Controllers/MultiSpeakerVoiceController.cs'            = 'EditorOrAbove'
    'src/VoiceService/Controllers/PhonemesController.cs'                     = 'EditorOrAbove'
    'src/VoiceService/Controllers/VoiceController.cs'                        = 'EditorOrAbove'

    # ----- Operator (21) -----
    'src/CinematicRenderService/Controllers/RenderQueueController.cs'        = 'OperatorOrAbove'
    'src/ContentService/Controllers/OrchestratorController.cs'               = 'OperatorOrAbove'
    'src/NarrativeService/Controllers/ConductorController.cs'                = 'OperatorOrAbove'
    'src/OrchestratorService/Controllers/AdaptiveController.cs'              = 'OperatorOrAbove'
    'src/OrchestratorService/Controllers/CinematicController.cs'             = 'OperatorOrAbove'
    'src/OrchestratorService/Controllers/CognitivePlanController.cs'         = 'OperatorOrAbove'
    'src/OrchestratorService/Controllers/ContentController.cs'               = 'OperatorOrAbove'
    'src/OrchestratorService/Controllers/ExperienceController.cs'            = 'OperatorOrAbove'
    'src/OrchestratorService/Controllers/FinalAcceptanceController.cs'       = 'OperatorOrAbove'
    'src/OrchestratorService/Controllers/FirstMovieController.cs'            = 'OperatorOrAbove'
    'src/OrchestratorService/Controllers/IntentController.cs'                = 'OperatorOrAbove'
    'src/OrchestratorService/Controllers/MultilingualRecipeController.cs'    = 'OperatorOrAbove'
    'src/OrchestratorService/Controllers/OrchestratorController.cs'          = 'OperatorOrAbove'
    'src/OrchestratorService/Controllers/OutcomeController.cs'               = 'OperatorOrAbove'
    'src/OrchestratorService/Controllers/PipelineController.cs'              = 'OperatorOrAbove'
    'src/OrchestratorService/Controllers/PublishProvenanceController.cs'     = 'OperatorOrAbove'
    'src/OrchestratorService/Controllers/RenderPathController.cs'            = 'OperatorOrAbove'
    'src/OrchestratorService/Controllers/SlideshowRecipeController.cs'       = 'OperatorOrAbove'
    'src/OrchestratorService/Controllers/WorldController.cs'                 = 'OperatorOrAbove'
    'src/OrchestratorService/Controllers/WorldSynthesisController.cs'        = 'OperatorOrAbove'
    'src/YouTubeService/Controllers/YouTubeController.cs'                    = 'OperatorOrAbove'

    # ----- Admin (10) -----
    'src/ContentService/Controllers/RumController.cs'                        = 'AdminOnly'
    'src/OrchestratorService/Controllers/CILBusController.cs'                = 'AdminOnly'
    'src/OrchestratorService/Controllers/CilFlowController.cs'               = 'AdminOnly'
    'src/OrchestratorService/Controllers/ConductAndTraceController.cs'       = 'AdminOnly'
    'src/OrchestratorService/Controllers/CostController.cs'                  = 'AdminOnly'
    'src/OrchestratorService/Controllers/ErseController.cs'                  = 'AdminOnly'
    'src/OrchestratorService/Controllers/MultiverseController.cs'            = 'AdminOnly'
    'src/OrchestratorService/Controllers/ParallaxController.cs'              = 'AdminOnly'
    'src/OrchestratorService/Controllers/PrivacyLedgerController.cs'         = 'AdminOnly'
    'src/OrchestratorService/Controllers/ReflectionController.cs'            = 'AdminOnly'
}

# Count + sanity-check coverage.
$controllers = Get-ChildItem -Path src -Recurse -Filter "*Controller.cs" `
    | Where-Object { $_.FullName -notmatch '\\bin\\|\\obj\\' } `
    | ForEach-Object { $_.FullName.Substring($PWD.Path.Length + 1).Replace('\','/') } `
    | Sort-Object

Write-Host "Discovered $($controllers.Count) controllers, map has $($map.Count) entries."
foreach ($c in $controllers) {
    if (-not $map.ContainsKey($c)) { throw "P1.6.1 map MISSING entry for: $c" }
}
foreach ($k in $map.Keys) {
    if ($controllers -notcontains $k) { throw "P1.6.1 map has stale entry: $k" }
}
Write-Host "Coverage check PASS: $($map.Count)/74 mapped."

# Rewrite each controller: replace exact line "[Authorize]" (P1.6 mechanical
# bare attribute) with "[Authorize(Roles = BharatRoles.<Tier>)]" and inject
# the `using SharedLibrary.Security;` directive if missing.
$changed = 0
foreach ($entry in $map.GetEnumerator()) {
    $rel  = $entry.Key
    $tier = $entry.Value
    $path = Join-Path $PWD $rel.Replace('/','\')
    $text = Get-Content -LiteralPath $path -Raw

    if ($text -notmatch '(?m)^\s*\[Authorize\]\s*$') {
        throw "$rel : expected bare [Authorize] line (P1.6 mechanical) - not found."
    }

    $newAttr = "[Authorize(Roles = BharatRoles.$tier)]"
    $regex   = New-Object System.Text.RegularExpressions.Regex '(?m)^(\s*)\[Authorize\]\s*$'
    $text2   = $regex.Replace($text, "`$1$newAttr", 1)

    if ($text2 -notmatch 'using\s+SharedLibrary\.Security\s*;') {
        # inject after the LAST top-level using of `using Microsoft.AspNetCore.Authorization;`
        $u = New-Object System.Text.RegularExpressions.Regex '(?m)^using\s+Microsoft\.AspNetCore\.Authorization\s*;\s*$'
        $text2 = $u.Replace($text2, "using Microsoft.AspNetCore.Authorization;`r`nusing SharedLibrary.Security;", 1)
    }

    if ($text2 -ne $text) {
        Set-Content -LiteralPath $path -Value $text2 -NoNewline
        $changed++
    }
}

Write-Host "Rewrote $changed controllers."
