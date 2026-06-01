// VL.cog.http — A1.5 wiring layer.
//
// Exposes JobCognitiveOrchestrator over HTTP so the Angular UI / curl /
// any external caller can drive the cognitive plane without learning the
// internal record shapes. Thin: shape DTOs in, run the pure orchestrator,
// shape DTOs out.
//
// Endpoints:
//
//   POST /api/cognitive/plan
//      Submit user intent + scene hints + asset intents ? returns a
//      fully-projected JobCognitivePlan as JSON. Useful as a preview /
//      dry-run before committing the job to the real pipeline.
//
//   GET  /api/cognitive/intents
//      Lists the available UserRenderIntent options (for the UI dropdown).
//
//   GET  /api/cognitive/engines
//      Returns the default render-engine capability set used when the
//      caller doesn't supply their own.
//
// Design constraints honored:
//   • The controller does NOT touch the database. It's a pure projection
//     of the cognitive plane.
//   • The orchestrator is static + pure, so no DI needed beyond ILogger.
//   • Capability set has a sensible production-aligned default; caller can
//     override per-request.
//   • The candidate-pool delegate is reconstructed from a request-supplied
//     dictionary so deterministic test scenarios round-trip cleanly.

using Microsoft.AspNetCore.Authorization;
using SharedLibrary.Security;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.Planning;
using SharedLibrary.Intelligence.VideoLab;

namespace OrchestratorService.Controllers;

[Authorize(Roles = BharatRoles.OperatorOrAbove)]
[ApiController]
[Route("api/cognitive")]
public sealed class CognitivePlanController : ControllerBase
{
    private readonly ILogger<CognitivePlanController> _logger;
    private readonly IJobOutcomeStore? _outcomes;
    private readonly IJobCognitivePlanStore? _planStore;
    private readonly IRenderOutputCacheStore? _dnaCache;
    private readonly OrchestratorService.Services.IRenderShortCircuitExecutor? _shortCircuitExecutor;
    private readonly OrchestratorService.Services.IRenderSavingsTelemetry? _savingsTelemetry;

    public CognitivePlanController(
        ILogger<CognitivePlanController> logger,
        IJobOutcomeStore? outcomes = null,
        IJobCognitivePlanStore? planStore = null,
        IRenderOutputCacheStore? dnaCache = null,
        OrchestratorService.Services.IRenderShortCircuitExecutor? shortCircuitExecutor = null,
        OrchestratorService.Services.IRenderSavingsTelemetry? savingsTelemetry = null)
    {
        _logger = logger;
        _outcomes = outcomes;
        _planStore = planStore;
        _dnaCache = dnaCache;
        _shortCircuitExecutor = shortCircuitExecutor;
        _savingsTelemetry = savingsTelemetry;
    }    // ---------------------------------------------------------------------
    // POST /api/cognitive/plan
    // ---------------------------------------------------------------------

    /// <summary>
    /// Project a JobCognitivePlan from a user intent + scene hints + asset intents.
    /// Pure preview: no persistence, no asset generation, no render dispatch.
    /// </summary>
    [HttpPost("plan")]
    [ProducesResponseType(typeof(CognitivePlanResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CognitivePlanResponse>> Plan([FromBody] CognitivePlanRequest request)
    {
        if (request is null) return BadRequest("request body required");
        if (string.IsNullOrWhiteSpace(request.ScriptHash))
            return BadRequest("scriptHash is required");
        if (request.SceneHints is null || request.SceneHints.Count == 0)
            return BadRequest("sceneHints must contain at least one scene");
        if (request.SceneAssetIntents is null)
            return BadRequest("sceneAssetIntents is required (use [] for silent scenes)");

        UserRenderIntent intent;
        try
        {
            intent = ParseIntent(request.UserIntent);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }

        var jobId = request.JobId ?? Guid.NewGuid();

        // 1. Resolve user intent ? SceneRenderPlan (VL.cog.intent)
        SceneRenderPlan modePlan;
        try
        {
            var hints = request.SceneHints
                .Select(h => new SceneHint(h.SceneNumber, h.IsHero, h.IsBattle, h.IsVerse, h.IsDialogue))
                .ToArray();
            modePlan = RenderIntentResolver.Resolve(jobId, intent, hints, DateTimeOffset.UtcNow);
        }
        catch (ArgumentException ex)
        {
            return BadRequest($"intent resolution failed: {ex.Message}");
        }

        // 2. Build capability set (caller override or production defaults)
        var capabilities = (request.Capabilities is { Count: > 0 })
            ? request.Capabilities.Select(MapCapability).ToArray()
            : DefaultCapabilities();

        // 3. Map scene asset intents
        var sceneIntents = request.SceneAssetIntents
            .Select(i => new SceneAssetIntent(
                i.SceneNumber,
                i.CharacterIds ?? Array.Empty<string>(),
                i.PropIds      ?? Array.Empty<string>(),
                i.BackgroundId,
                i.NeedsVoice,
                i.NeedsBgm))
            .ToArray();

        // 4. Build candidate pool from request-supplied scoring dictionary.
        //    Empty / missing entries ? Regenerate verdicts. The request
        //    deliberately doesn't try to *score* candidates — that's a
        //    job for the AssetIntelligenceService upstream.
        AssetCandidatePool pool = req =>
        {
            if (request.CandidateScores is null) return Array.Empty<AssetCandidate>();
            return request.CandidateScores.TryGetValue(req.SlotId, out var list) && list is not null
                ? list.Select(c => new AssetCandidate(c.AssetId, c.SimilarityScore, c.SuitabilityScore, c.IsLibraryFallback)).ToArray()
                : Array.Empty<AssetCandidate>();
        };

        // 5. Run the cognitive plane.
        JobCognitivePlan plan;
        try
        {
            // Phase H — feed cached learning-loop priors when available. When
            // _outcomes is null (cold-start tests) or no refresh has run yet,
            // priors stay null and the orchestrator runs the byte-identical
            // pre-Phase-F path.
            var priors = _outcomes?.GetCachedPriors();
            var hasPriors = priors is not null && priors.TotalSampleCount > 0;

            plan = JobCognitiveOrchestrator.Run(new JobCognitiveRequest(
                JobId:         jobId,
                ScriptHash:    request.ScriptHash,
                ModePlan:      modePlan,
                Capabilities:  capabilities,
                SceneIntents:  sceneIntents,
                CandidatePool: pool,
                FallbackPolicy:null,
                QueueDepth:    request.QueueDepth,
                Priors:        hasPriors ? priors : null,
                Intent:        hasPriors ? intent : null));
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Cognitive plan rejected for job {JobId}", jobId);
            return BadRequest(ex.Message);
        }

        _logger.LogInformation(
            "Cognitive plan for {JobId}: intent={Intent} stage={Stage} ready={Ready} eta_p50_ms={Eta}",
            jobId, intent, plan.FinalStage, plan.IsReadyToRender, plan.Eta.P50Ms);

        // Innovation 4.1 — Replay Vault: persist a slim snapshot so the
        // render-completion handlers can build a RICH JobOutcomeRecord at
        // outcome-time. Best-effort: never break the plan response on a
        // persistence hiccup.
        //
        // Innovation 4.2 — Cinematic DNA Fingerprint: compute the
        // fingerprint from the projected plan + scene intents and store it
        // ON the snapshot. The render-completion handler then upserts the
        // fingerprint ? SourceJobId cache entry on render success.
        var fingerprint = CinematicDnaFingerprint.Compute(
            request.ScriptHash, intent, plan, sceneIntents);

        if (_planStore is not null)
        {
            try
            {
                var snapshot = JobCognitivePlanSnapshot.From(
                    plan, request.ScriptHash, intent, DateTimeOffset.UtcNow, sceneIntents);
                await _planStore.SaveAsync(snapshot, HttpContext.RequestAborted);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex,
                    "Replay Vault: snapshot save failed for JobId={JobId}", jobId);
            }
        }

        // Innovation 4.2 — surface cache-hit info on the response so the
        // caller (UI / orchestrator decision layer) can short-circuit and
        // serve the prior MP4 instead of paying for another render.
        RenderOutputCacheEntry? hit = null;
        if (_dnaCache is not null)
        {
            try
            {
                hit = await _dnaCache.GetAsync(fingerprint, HttpContext.RequestAborted);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex,
                    "Cinematic DNA: cache lookup failed for fingerprint={Fp}", fingerprint);
            }
        }

        // Innovation 4.5 — Cache-Hit Short-Circuit: project the *decision*
        // (skip render or proceed) from the lookup result + plan + policy.
        // Pure projection; the actual render-dispatch skip lives in a
        // follow-on lifecycle-gate patch.
        var shortCircuit = RenderShortCircuitPlanner.Plan(
            fingerprint, intent, plan, hit, policy: null, nowUtc: DateTimeOffset.UtcNow);

        if (shortCircuit.ShouldShortCircuit)
        {
            _logger.LogInformation(
                "Cinematic DNA short-circuit APPROVED for JobId={JobId}: source={Source}, savings={SavingsMs}ms",
                jobId, shortCircuit.SourceJobId, shortCircuit.EstimatedSavingsMs);
        }

        return Ok(CognitivePlanResponse.From(plan, intent, fingerprint, hit, shortCircuit));
    }

    // ---------------------------------------------------------------------
    // POST /api/cognitive/short-circuit
    // ---------------------------------------------------------------------

    /// <summary>
    /// Innovation 4.5b — Lifecycle-Gate Skip. Given a fingerprint that
    /// produced an Approved short-circuit decision at plan-time, invoke
    /// the executor: bump the cache-hit counter and publish a synthetic
    /// RenderReadyEvent so the existing render-completion lifecycle sees
    /// a normal completion event without paying for an actual render.
    /// </summary>
    [HttpPost("short-circuit")]
    [ProducesResponseType(typeof(ShortCircuitOutcomeDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ShortCircuitOutcomeDto>> ShortCircuit(
        [FromBody] ShortCircuitRequest request)
    {
        if (request is null) return BadRequest("request body required");
        if (request.JobId == Guid.Empty) return BadRequest("jobId required");
        if (string.IsNullOrWhiteSpace(request.Fingerprint))
            return BadRequest("fingerprint required");
        if (request.TotalScenes < 0)
            return BadRequest("totalScenes must be = 0");

        if (_shortCircuitExecutor is null || _dnaCache is null)
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                "short-circuit executor or cache store not configured.");

        UserRenderIntent intent;
        try
        {
            intent = ParseIntent(request.UserIntent);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }

        // Re-fetch the cache row server-side (defence-in-depth — never
        // trust caller-supplied SourceJobId / age / savings).
        RenderOutputCacheEntry? hit;
        try
        {
            hit = await _dnaCache.GetAsync(request.Fingerprint, HttpContext.RequestAborted);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Short-circuit: cache lookup failed for fingerprint={Fp}", request.Fingerprint);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "cache lookup failed.");
        }

        if (hit is null)
            return Conflict("no cache entry for this fingerprint — re-run /plan first.");

        // Re-project the decision server-side using the request's predicted
        // P50. We don't reconstruct the full JobCognitivePlan — the planner
        // overload accepts the P50 directly.
        var decision = RenderShortCircuitPlanner.Plan(
            request.Fingerprint, intent, request.PredictedP50Ms, hit, policy: null,
            nowUtc: DateTimeOffset.UtcNow);

        if (!decision.ShouldShortCircuit)
            return Conflict(new
            {
                verdict = decision.Verdict.ToString(),
                reason  = decision.Reason,
            });

        var outcome = await _shortCircuitExecutor.ExecuteAsync(
            request.JobId, decision, request.TotalScenes, HttpContext.RequestAborted);

        return Ok(ShortCircuitOutcomeDto.From(outcome));
    }

    // ---------------------------------------------------------------------
    // GET /api/cognitive/intents
    // ---------------------------------------------------------------------

    [HttpGet("intents")]
    [ProducesResponseType(typeof(IReadOnlyList<IntentDescriptor>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<IntentDescriptor>> ListIntents() => Ok(IntentCatalog);

    // ---------------------------------------------------------------------
    // GET /api/cognitive/engines
    // ---------------------------------------------------------------------

    [HttpGet("engines")]
    [ProducesResponseType(typeof(IReadOnlyList<EngineCapabilityDto>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<EngineCapabilityDto>> ListEngines() =>
        Ok(DefaultCapabilities().Select(EngineCapabilityDto.From).ToArray());

    // ---------------------------------------------------------------------
    // GET /api/cognitive/savings — Innovation 4.6 savings dashboard
    // ---------------------------------------------------------------------

    /// <summary>
    /// Aggregate render-savings summary: total ms saved by the cinematic-DNA
    /// cache, top reused fingerprints, and per-intent breakdown.
    /// </summary>
    [HttpGet("savings")]
    [ProducesResponseType(typeof(OrchestratorService.Services.RenderSavingsSummary), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<OrchestratorService.Services.RenderSavingsSummary>> GetSavings(
        [FromQuery] int topN = 10,
        CancellationToken ct = default)
    {
        if (_savingsTelemetry is null)
        {
            _logger.LogWarning("GET /api/cognitive/savings: IRenderSavingsTelemetry not configured.");
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { error = "Savings telemetry is not configured on this orchestrator instance." });
        }

        try
        {
            var summary = await _savingsTelemetry.GetSummaryAsync(topN, ct);
            return Ok(summary);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GET /api/cognitive/savings: telemetry query failed.");
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { error = "Savings telemetry query failed.", detail = ex.Message });
        }
    }

    // --- Helpers --------------------------------------------------------

    private static UserRenderIntent ParseIntent(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            throw new ArgumentException("userIntent is required.");
        if (!Enum.TryParse<UserRenderIntent>(raw, ignoreCase: true, out var parsed))
            throw new ArgumentException($"unknown userIntent '{raw}'. Use GET /api/cognitive/intents to list.");
        if (parsed == UserRenderIntent.Auto)
            throw new ArgumentException("userIntent=Auto is handled by the ML.NET planner upstream, not by this endpoint.");
        return parsed;
    }

    private static RenderEngineCapability MapCapability(EngineCapabilityDto d)
    {
        var modes = (d.SupportedModes ?? Array.Empty<string>())
            .Select(m => Enum.Parse<RenderMode>(m, ignoreCase: true))
            .ToArray();
        return new RenderEngineCapability(
            EngineId:           d.EngineId,
            SupportedModes:     modes,
            IsAsyncWorker:      d.IsAsyncWorker,
            MaxConcurrentJobs:  d.MaxConcurrentJobs,
            RunningJobCount:    d.RunningJobCount,
            IsHealthy:          d.IsHealthy,
            Preference:         d.Preference);
    }

    /// <summary>
    /// Production-aligned default engine roster:
    ///   • ffmpeg-cinematic   — Parallax2_5D / WorldSim / CharacterAnimated (sync)
    ///   • shotstack          — Slideshow (sync)
    ///   • blender-worker     — Blender modes (async, separate worker per critic rule)
    /// </summary>
    private static RenderEngineCapability[] DefaultCapabilities() => new[]
    {
        new RenderEngineCapability(
            EngineId:           "ffmpeg-cinematic",
            SupportedModes:     new[] { RenderMode.Parallax2_5D, RenderMode.WorldSim, RenderMode.CharacterAnimated },
            IsAsyncWorker:      false,
            MaxConcurrentJobs:  16,
            RunningJobCount:    0,
            IsHealthy:          true,
            Preference:         10),
        new RenderEngineCapability(
            EngineId:           "shotstack",
            SupportedModes:     new[] { RenderMode.Slideshow },
            IsAsyncWorker:      false,
            MaxConcurrentJobs:  32,
            RunningJobCount:    0,
            IsHealthy:          true,
            Preference:         10),
        new RenderEngineCapability(
            EngineId:           "blender-worker",
            SupportedModes:     new[] { RenderMode.BlenderParametric, RenderMode.BlenderAutoDirected },
            IsAsyncWorker:      true,
            MaxConcurrentJobs:  4,
            RunningJobCount:    0,
            IsHealthy:          true,
            Preference:         10),
    };

    private static readonly IReadOnlyList<IntentDescriptor> IntentCatalog = new[]
    {
        new IntentDescriptor("SlideshowFast",     "?? Slideshow Fast",     "Cheapest + fastest. Every scene as a slideshow."),
        new IntentDescriptor("Parallax2_5D",     "?? Cinematic 2.5D",     "Premium 2.5D parallax for the whole video."),
        new IntentDescriptor("Premium3D",         "?? Premium 3D",         "Full Blender 3D for every scene."),
        new IntentDescriptor("HybridCinematic",   "??? Hybrid Cinematic",  "2.5D backbone with 3D Blender on hero scenes."),
        new IntentDescriptor("KidsAnimated",      "?? Kids Animated",      "Sprite character animation, with Blender for hero scenes."),
        new IntentDescriptor("SpiritualCalm",     "?? Spiritual Calm",     "Slideshow on verses, 2.5D cinematic otherwise."),
        new IntentDescriptor("MythologicalEpic",  "??? Mythological Epic", "Blender on battle scenes, 2.5D on dialogue."),
        new IntentDescriptor("NewsExplainer",     "?? News / Explainer",   "Every scene as a slideshow — fast and clear."),
    };
}

// -------------------------------------------------------------------------
// Request DTOs
// -------------------------------------------------------------------------

public sealed record CognitivePlanRequest(
    string ScriptHash,
    string UserIntent,
    IReadOnlyList<SceneHintDto> SceneHints,
    IReadOnlyList<SceneAssetIntentDto> SceneAssetIntents,
    Guid? JobId = null,
    IReadOnlyList<EngineCapabilityDto>? Capabilities = null,
    IReadOnlyDictionary<string, IReadOnlyList<AssetCandidateDto>>? CandidateScores = null,
    int QueueDepth = 0);

public sealed record SceneHintDto(
    int SceneNumber,
    bool IsHero    = false,
    bool IsBattle  = false,
    bool IsVerse   = false,
    bool IsDialogue = false);

public sealed record SceneAssetIntentDto(
    int SceneNumber,
    IReadOnlyList<string>? CharacterIds = null,
    IReadOnlyList<string>? PropIds = null,
    string? BackgroundId = null,
    bool NeedsVoice = false,
    bool NeedsBgm = false);

public sealed record EngineCapabilityDto(
    string EngineId,
    IReadOnlyList<string> SupportedModes,
    bool IsAsyncWorker,
    int MaxConcurrentJobs,
    int RunningJobCount,
    bool IsHealthy,
    int Preference)
{
    public static EngineCapabilityDto From(RenderEngineCapability c) =>
        new(c.EngineId,
            c.SupportedModes.Select(m => m.ToString()).ToArray(),
            c.IsAsyncWorker, c.MaxConcurrentJobs, c.RunningJobCount, c.IsHealthy, c.Preference);
}

public sealed record AssetCandidateDto(
    string AssetId,
    double SimilarityScore,
    double SuitabilityScore,
    bool IsLibraryFallback);

public sealed record IntentDescriptor(string Id, string DisplayName, string Description);

// -------------------------------------------------------------------------
// Response DTOs (flatten the cognitive plan for JSON friendliness)
// -------------------------------------------------------------------------

public sealed record CognitivePlanResponse(
    Guid JobId,
    string Intent,
    string FinalStage,
    bool IsReadyToRender,
    ProfileSummaryDto Profile,
    RoutingSummaryDto Routing,
    AssetPlanSummaryDto AssetPlan,
    ReadinessSummaryDto Readiness,
    EtaSummaryDto Eta,
    IReadOnlyList<LifecycleStepDto> LifecycleTrace,
    IReadOnlyList<SceneAssignmentDto> SceneAssignments,
    string DnaFingerprint = "",
    bool DnaCacheHit = false,
    Guid? CachedSourceJobId = null,
    DateTimeOffset? CachedAtUtc = null,
    long? CachedActualWallTimeMs = null,
    ShortCircuitDto? ShortCircuit = null)
{
    public static CognitivePlanResponse From(
        JobCognitivePlan p,
        UserRenderIntent intent,
        string fingerprint = "",
        RenderOutputCacheEntry? cacheHit = null,
        RenderShortCircuitDecision? shortCircuit = null) =>
        new(
            JobId:           p.JobId,
            Intent:          intent.ToString(),
            FinalStage:      p.FinalStage.ToString(),
            IsReadyToRender: p.IsReadyToRender,
            Profile: new ProfileSummaryDto(
                TotalSceneCount:   p.Profile.TotalSceneCount,
                BlenderSceneCount: p.Profile.BlenderSceneCount,
                DominantMode:      p.Profile.DominantMode.ToString()),
            Routing: new RoutingSummaryDto(
                IsFullyRoutable:        p.Routing.IsFullyRoutable,
                SyncSceneCount:         p.Routing.SyncSceneCount,
                AsyncWorkerSceneCount:  p.Routing.AsyncWorkerSceneCount,
                FallbackSceneCount:     p.Routing.FallbackSceneCount,
                UnroutableSceneNumbers: p.Routing.UnroutableSceneNumbers,
                Batches: p.Routing.Batches
                    .Select(b => new EngineBatchDto(b.EngineId, b.SceneCount, b.IsAsyncWorker)).ToArray()),
            AssetPlan: new AssetPlanSummaryDto(
                TotalRequirements:     p.AssetPlan.Requirements.Count,
                CharacterCount:        p.AssetPlan.CharacterRequirementCount,
                PropCount:             p.AssetPlan.PropRequirementCount,
                BackgroundCount:       p.AssetPlan.BackgroundRequirementCount,
                VoiceCount:            p.AssetPlan.VoiceRequirementCount,
                BgmCount:              p.AssetPlan.BgmRequirementCount,
                Image2DCount:          p.AssetPlan.Image2DCount,
                StaticImageCount:      p.AssetPlan.StaticImageCount,
                Model3DCount:          p.AssetPlan.Model3DCount,
                AudioCount:            p.AssetPlan.AudioCount,
                SkippedSceneNumbers:   p.AssetPlan.SkippedSceneNumbers,
                SlotIds:               p.AssetPlan.Bindings.Select(b => b.SlotId).ToArray()),
            Readiness: new ReadinessSummaryDto(
                IsReadyToRender:  p.Readiness.IsReadyToRender,
                TotalSlotCount:   p.Readiness.TotalSlotCount,
                ReuseCount:       p.Readiness.ReuseCount,
                SoftReuseCount:   p.Readiness.SoftReuseCount,
                FallbackCount:    p.Readiness.FallbackCount,
                RegenerateCount:  p.Readiness.RegenerateCount,
                BlockedCount:     p.Readiness.BlockedCount),
            Eta: new EtaSummaryDto(
                P50Ms:         p.Eta.P50Ms,
                P90Ms:         p.Eta.P90Ms,
                Confidence:    p.Eta.Confidence,
                IsRenderable:  p.Eta.IsRenderable,
                AssetCostMs:   p.Eta.AssetCostMs,
                QueueCostMs:   p.Eta.QueueCostMs,
                BlenderCostMs: p.Eta.BlenderCostMs,
                RenderCostMs:  p.Eta.RenderCostMs,
                Breakdown:     p.Eta.Breakdown),
            LifecycleTrace: p.LifecycleTrace
                .Select(t => new LifecycleStepDto(t.From.ToString(), t.To.ToString(), t.Outcome.ToString(), t.Reason))
                .ToArray(),
            SceneAssignments: p.Routing.Assignments
                .Select(a => new SceneAssignmentDto(
                    a.SceneNumber, a.OriginalMode.ToString(), a.EffectiveMode.ToString(),
                    a.EngineId, a.IsAsyncWorker, a.UsedFallback, a.Reason))
                .ToArray(),
            DnaFingerprint:         fingerprint,
            DnaCacheHit:            cacheHit is not null,
            CachedSourceJobId:      cacheHit?.SourceJobId,
            CachedAtUtc:            cacheHit?.CompletedAtUtc,
            CachedActualWallTimeMs: cacheHit?.ActualWallTimeMs,
            ShortCircuit:           shortCircuit is null ? null : ShortCircuitDto.From(shortCircuit));
}

public sealed record ShortCircuitDto(
    string Verdict,
    bool ShouldShortCircuit,
    string Fingerprint,
    Guid? SourceJobId,
    DateTimeOffset? CachedAtUtc,
    long? CachedActualWallTimeMs,
    long EstimatedSavingsMs,
    string Reason)
{
    public static ShortCircuitDto From(RenderShortCircuitDecision d) =>
        new(d.Verdict.ToString(), d.ShouldShortCircuit, d.Fingerprint,
            d.SourceJobId, d.CachedAtUtc, d.CachedActualWallTimeMs,
            d.EstimatedSavingsMs, d.Reason);
}

// -------------------------------------------------------------------------
// Short-circuit endpoint DTOs (Innovation 4.5b)
// -------------------------------------------------------------------------

public sealed record ShortCircuitRequest(
    Guid JobId,
    string Fingerprint,
    string UserIntent,
    int TotalScenes,
    double PredictedP50Ms = 0);

public sealed record ShortCircuitOutcomeDto(
    string Status,
    Guid JobId,
    Guid? SyntheticBatchId,
    Guid? SourceJobId,
    string Fingerprint,
    long EstimatedSavingsMs,
    int ArtifactsCopied,
    long ArtifactBytesCopied,
    string Reason)
{
    public static ShortCircuitOutcomeDto From(OrchestratorService.Services.RenderShortCircuitOutcome o) =>
        new(o.Status.ToString(), o.JobId, o.SyntheticBatchId, o.SourceJobId,
            o.Fingerprint, o.EstimatedSavingsMs,
            o.ArtifactsCopied, o.ArtifactBytesCopied, o.Reason);
}

public sealed record ProfileSummaryDto(int TotalSceneCount, int BlenderSceneCount, string DominantMode);

public sealed record RoutingSummaryDto(
    bool IsFullyRoutable, int SyncSceneCount, int AsyncWorkerSceneCount,
    int FallbackSceneCount, IReadOnlyList<int> UnroutableSceneNumbers,
    IReadOnlyList<EngineBatchDto> Batches);

public sealed record EngineBatchDto(string EngineId, int SceneCount, bool IsAsyncWorker);

public sealed record AssetPlanSummaryDto(
    int TotalRequirements, int CharacterCount, int PropCount, int BackgroundCount,
    int VoiceCount, int BgmCount, int Image2DCount, int StaticImageCount,
    int Model3DCount, int AudioCount, IReadOnlyList<int> SkippedSceneNumbers,
    IReadOnlyList<string> SlotIds);

public sealed record ReadinessSummaryDto(
    bool IsReadyToRender, int TotalSlotCount, int ReuseCount, int SoftReuseCount,
    int FallbackCount, int RegenerateCount, int BlockedCount);

public sealed record EtaSummaryDto(
    double P50Ms, double P90Ms, double Confidence, bool IsRenderable,
    double AssetCostMs, double QueueCostMs, double BlenderCostMs, double RenderCostMs,
    string Breakdown);

public sealed record LifecycleStepDto(string From, string To, string Outcome, string Reason);

public sealed record SceneAssignmentDto(
    int SceneNumber, string OriginalMode, string EffectiveMode,
    string? EngineId, bool IsAsyncWorker, bool UsedFallback, string Reason);
