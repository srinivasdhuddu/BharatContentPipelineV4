// VL.cog.orchestrator — Job Cognitive Orchestrator (A1 wiring layer).
//
// The five pure cognitive surfaces — Profiler, Router, AssetPlanner,
// ReuseEngine, EtaCalculator + Lifecycle gates — already compose
// individually. This file fuses them into a SINGLE callable unit so the
// running orchestrator service (HTTP / message-handler / saga) can drive
// the whole cognitive plane in one round-trip.
//
// What it locks (the architecture review's A1 promise):
//
//   "When a job arrives, the cognitive plane should produce a
//    JobCognitivePlan in one go: mode profile + routing + asset plan +
//    readiness + ETA + lifecycle stage. The wiring layer is just I/O
//    around this composition."
//
// The orchestrator stays PURE:
//   • No I/O. Caller pre-loads SceneRenderPlan / intents / capabilities.
//   • No clock. Lifecycle uses Created → AdvanceToFixedPoint deterministically.
//   • No DB. The candidate pool is a Func<> delegate the caller supplies.
//   • Same inputs → byte-stable JobCognitivePlan (locked by test).
//
// What this gives the running service:
//   • One call site. No risk of skipping a surface (e.g. forgetting routing
//     before asset plan, which would generate Blender 3D models for a
//     fallback-degraded scene — exactly the cost bug the review warned about).
//   • Replayable. Every JobCognitivePlan can be re-projected from the same
//     inputs for incident triage / regression diff.
//   • Composable. The HTTP controller, the RabbitMQ message handler, and
//     the IntegrationTests all call the same Run() method.

using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Intelligence.Planning;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>Caller delegate: produce candidate assets for a given requirement.</summary>
/// <remarks>
/// Pure-injection seam. In production the AssetIntelligenceService runs the
/// ML.NET embedding similarity + GPT suitability passes and returns scored
/// candidates. In tests, the caller supplies a hand-crafted pool.
/// </remarks>
public delegate IReadOnlyList<AssetCandidate> AssetCandidatePool(AssetRequirement requirement);

/// <summary>
/// Inputs to one cognitive-plane projection. Everything required to drive
/// the five surfaces from script-locked through lifecycle fixed-point.
/// </summary>
/// <remarks>
/// Phase F — Loop Closure: <see cref="Priors"/> + <see cref="Intent"/> are
/// optional. When BOTH supplied, the orchestrator (a) demotes engines the
/// journal flagged unhealthy, and (b) biases the ETA by the intent's drift
/// factor (scaled by confidence). When EITHER is null, the system runs in
/// "cold-start mode" (no learning applied) — locked by test.
/// </remarks>
public sealed record JobCognitiveRequest(
    Guid JobId,
    string ScriptHash,
    SceneRenderPlan ModePlan,
    IReadOnlyList<RenderEngineCapability> Capabilities,
    IReadOnlyList<SceneAssetIntent> SceneIntents,
    AssetCandidatePool CandidatePool,
    RenderModeFallbackPolicy? FallbackPolicy = null,
    int QueueDepth = 0,
    bool RenderIRBuilt = false,
    string? RenderArtifactKey = null,
    bool ConcatPlanReady = false,
    string? ExportArtifactKey = null,
    RenderOutcomePriors? Priors = null,
    UserRenderIntent? Intent = null);

/// <summary>
/// Phase F — Loop Closure transparency record. Captures EXACTLY what the
/// learning loop changed, so the UI / audit log can show "we adjusted your
/// ETA upward by 1.5× because of 30 historical samples".
/// </summary>
public sealed record LearnedAdjustments(
    /// <summary>Engine IDs demoted to IsHealthy=false by journal verdict.</summary>
    IReadOnlyList<string> EnginesDemoted,
    /// <summary>Intent prior's drift factor that was blended into the ETA.</summary>
    double EtaDriftFactor,
    /// <summary>Intent prior's confidence (0..1) — drives the blend weight.</summary>
    double EtaConfidence,
    /// <summary>P50 the cold-start ETA would have produced, before BiasEta.</summary>
    double PreBiasP50Ms,
    /// <summary>P50 after BiasEta — equals PreBiasP50Ms when Confidence=0.</summary>
    double PostBiasP50Ms,
    /// <summary>True iff Priors + Intent were supplied AND any change was made.</summary>
    bool LearningWasApplied)
{
    /// <summary>Sentinel for cold-start (no priors / no intent).</summary>
    public static readonly LearnedAdjustments None =
        new(Array.Empty<string>(), 1.0, 0.0, 0.0, 0.0, false);
}

/// <summary>The fully-composed cognitive output for a job.</summary>
public sealed record JobCognitivePlan(
    Guid JobId,
    JobRenderModeProfile Profile,
    RenderEngineRoutingPlan Routing,
    JobAssetPlan AssetPlan,
    IReadOnlyList<AssetReuseVerdict> Verdicts,
    JobAssetReadiness Readiness,
    JobEtaEstimate Eta,
    IReadOnlyList<JobLifecycleTransition> LifecycleTrace,
    JobLifecycleStage FinalStage,
    bool IsReadyToRender,
    LearnedAdjustments LearnedAdjustments);

public static class JobCognitiveOrchestrator
{
    /// <summary>
    /// Run the full cognitive plane for one job. Pure, deterministic,
    /// composes all five surfaces in the locked order.
    /// </summary>
    public static JobCognitivePlan Run(JobCognitiveRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.ModePlan);
        ArgumentNullException.ThrowIfNull(request.Capabilities);
        ArgumentNullException.ThrowIfNull(request.SceneIntents);
        ArgumentNullException.ThrowIfNull(request.CandidatePool);
        if (string.IsNullOrWhiteSpace(request.ScriptHash))
            throw new ArgumentException("ScriptHash is required.", nameof(request));

        // 1. Mode profile (VL.cog.mode)
        var profile = JobRenderModeProfiler.Build(request.ModePlan);

        // 2. Engine routing (VL.cog.route) — Phase F: filter out engines the
        //    journal has flagged unhealthy. Demotion is a STRICT subset of the
        //    caller-supplied roster (we never invent engines), so when the
        //    learning loop is silent the routing is byte-identical.
        var (effectiveCaps, demoted) = ApplyHealthFilter(request.Capabilities, request.Priors);
        var routing = RenderEngineRouter.Plan(
            profile, request.ModePlan, effectiveCaps, request.FallbackPolicy);

        // 3. Asset plan (VL.cog.assetplan) — honors EFFECTIVE mode + skips unroutable
        var assetPlan = AssetPlanProjector.Project(
            request.JobId, request.ModePlan, routing, request.SceneIntents);

        // 4. Reuse decisions (VL.cog.reuse) — caller supplies candidate pool
        var verdicts = new List<AssetReuseVerdict>(assetPlan.Requirements.Count);
        foreach (var req in assetPlan.Requirements)
        {
            var candidates = request.CandidatePool(req) ?? Array.Empty<AssetCandidate>();
            verdicts.Add(AssetReuseEngine.Decide(req, candidates));
        }
        var readiness = AssetReuseEngine.Rollup(verdicts);

        // 5. ETA (VL.cog.eta) — Blender count fed by routing's async-worker count
        var rawEta = EtaCalculator.Estimate(new JobEtaInput(
            Readiness:       readiness,
            QueueDepth:      request.QueueDepth,
            BlenderJobCount: routing.AsyncWorkerSceneCount));

        // 5b. Phase F — Loop Closure: bias the ETA by the intent's prior. When
        //     priors / intent are missing, BiasEta is a no-op (Confidence=0).
        var (eta, adjustments) = ApplyLearningLoop(rawEta, request.Priors, request.Intent, demoted);

        // 6. Lifecycle drive (VL.cog.lifecycle) — fixed-point from Created
        var context = new JobLifecycleContext(
            ScriptHash:            request.ScriptHash,
            ModeProfile:           profile,
            AssetRequirementCount: assetPlan.Requirements.Count,
            Readiness:             readiness,
            HasRenderIR:           request.RenderIRBuilt,
            RenderArtifactKey:     request.RenderArtifactKey,
            ConcatPlanReady:       request.ConcatPlanReady,
            EtaEstimate:           eta,
            ExportArtifactKey:     request.ExportArtifactKey);

        var trace = JobLifecycleCoordinator.AdvanceToFixedPoint(JobLifecycleStage.Created, context);
        var finalStage = trace.Count == 0 ? JobLifecycleStage.Created : trace[^1].To;

        // Ready-to-render = readiness gate cleared AND routing fully routable.
        // Either failure must STOP the lifecycle from advancing past Stage 5.
        var isReadyToRender = readiness.IsReadyToRender && routing.IsFullyRoutable;

        return new JobCognitivePlan(
            JobId:              request.JobId,
            Profile:            profile,
            Routing:            routing,
            AssetPlan:          assetPlan,
            Verdicts:           verdicts,
            Readiness:          readiness,
            Eta:                eta,
            LifecycleTrace:     trace,
            FinalStage:         finalStage,
            IsReadyToRender:    isReadyToRender,
            LearnedAdjustments: adjustments);
    }

    // ─── Phase F helpers (Loop Closure) ────────────────────────────────

    /// <summary>
    /// Apply the journal's engine-health verdicts: demote unhealthy engines
    /// to <c>IsHealthy=false</c>. Returns a strict subset (never adds, never
    /// reorders) so the cold-start path is byte-identical when priors are null.
    /// </summary>
    private static (IReadOnlyList<RenderEngineCapability> effective, IReadOnlyList<string> demoted)
        ApplyHealthFilter(
            IReadOnlyList<RenderEngineCapability> caps,
            RenderOutcomePriors? priors)
    {
        if (priors is null || priors.ByEngine.Count == 0)
            return (caps, Array.Empty<string>());

        var unhealthy = priors.ByEngine
            .Where(e => !e.IsRecommendedHealthy)
            .Select(e => e.EngineId)
            .ToHashSet(StringComparer.Ordinal);

        if (unhealthy.Count == 0) return (caps, Array.Empty<string>());

        var demoted = new List<string>();
        var rebuilt = new List<RenderEngineCapability>(caps.Count);
        foreach (var c in caps)
        {
            if (c.IsHealthy && unhealthy.Contains(c.EngineId))
            {
                demoted.Add(c.EngineId);
                rebuilt.Add(c with { IsHealthy = false });
            }
            else
            {
                rebuilt.Add(c);
            }
        }
        // Cost-guard: NEVER zero out the entire roster. If the demotion would
        // leave zero healthy engines, abort the demotion — a degraded engine
        // beats no engine at all (the user wants their job to render).
        if (rebuilt.All(c => !c.IsHealthy))
            return (caps, Array.Empty<string>());

        return (rebuilt, demoted);
    }

    /// <summary>
    /// Bias the ETA by the intent's prior (Phase E projection). When priors
    /// or intent are missing, returns the ETA unchanged with sentinel
    /// <see cref="LearnedAdjustments.None"/> — locks the cold-start contract.
    /// </summary>
    private static (JobEtaEstimate eta, LearnedAdjustments adjustments) ApplyLearningLoop(
        JobEtaEstimate rawEta,
        RenderOutcomePriors? priors,
        UserRenderIntent? intent,
        IReadOnlyList<string> demoted)
    {
        if (priors is null || intent is null)
            return (rawEta, LearnedAdjustments.None with { EnginesDemoted = demoted });

        var prior = priors.For(intent.Value);
        var biased = prior.BiasEta(rawEta);
        var changed = demoted.Count > 0
                      || (rawEta.IsRenderable && Math.Abs(biased.P50Ms - rawEta.P50Ms) > 1e-9);

        return (biased, new LearnedAdjustments(
            EnginesDemoted:     demoted,
            EtaDriftFactor:     prior.EtaDriftFactor,
            EtaConfidence:      prior.Confidence,
            PreBiasP50Ms:       rawEta.P50Ms,
            PostBiasP50Ms:      biased.P50Ms,
            LearningWasApplied: changed));
    }
}
