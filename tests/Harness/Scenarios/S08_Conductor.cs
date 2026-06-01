using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BharatHarness.Cost;
using SharedLibrary.Intelligence.Decisions;
using SharedLibrary.Intelligence.Execution;
using SharedLibrary.Intelligence.Feedback;
using SharedLibrary.Intelligence.Identity;
using SharedLibrary.Intelligence.Planning;
using SharedLibrary.Intelligence.Priority;
using SharedLibrary.Intelligence.Seed;

namespace BharatHarness.Scenarios;

/// <summary>
/// STAGE.5 — Cinematic Conductor scenario.
///
/// Drives the Bhagavad-Gita seed (<see cref="IntelSeedData"/>) through
/// <see cref="HeuristicCinematicConductor"/> and asserts the produced
/// <see cref="ExperiencePlan"/> bundles every INTEL contract output.  Then
/// passes the plan through <see cref="HeuristicEtaEngine"/> and verifies the
/// confirmation gate fires when the policy threshold is breached.
///
/// Sub-steps:
///   A. Conductor produces a non-null ExperiencePlan with 3 SceneExecutionPlans.
///   B. Plan carries SceneRenderPlan, AssetReadinessSchedule, identity checks,
///      ML predictions, and a non-empty rationale.
///   C. ETA engine returns positive P50/P90 and emits a confirmation token
///      when policy thresholds are tight.
///   D. ETA engine SKIPS confirmation token when thresholds are loose.
/// </summary>
public sealed class S08_Conductor : IScenario
{
    public string Id => "S08";
    public string Description =>
        "Cinematic Conductor — INTEL fan-in → ExperiencePlan → ETA + confirmation gate.";

    public Task<ScenarioResult> RunAsync(ScenarioContext context, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        var failures = new List<string>();
        var artefacts = new List<string>();

        var conductor = new HeuristicCinematicConductor(
            planner: new HeuristicSceneRenderModePlanner(),
            resolver: new CriticalPathResolver(),
            identity: new CosineIdentityValidator(),
            renderMode: new HeuristicRenderModeClassifier(),
            reuse: new HeuristicAssetReusePredictor(),
            complexity: new HeuristicSceneComplexityScorer(),
            retention: new HeuristicRetentionPredictor(),
            feedback: new InMemoryFeedbackEngine());

        // ── A. Conduct ─────────────────────────────────────────────────────
        var plan = conductor.ConductAsync(
            jobId: IntelSeedData.SampleJobId,
            scenes: IntelSeedData.Scenes,
            characters: IntelSeedData.Identities,
            assetGraph: IntelSeedData.BuildAssetGraph(),
            policy: ConductorPolicy.Default,
            ct: ct).GetAwaiter().GetResult();

        if (plan is null) { failures.Add("conductor returned null plan"); goto Done; }
        if (plan.Scenes.Count != 3)
            failures.Add($"expected 3 SceneExecutionPlans, got {plan.Scenes.Count}");
        if (plan.Source != HeuristicCinematicConductor.SourceTag)
            failures.Add($"expected source '{HeuristicCinematicConductor.SourceTag}', got '{plan.Source}'");

        // ── B. Plan bundles every INTEL contract ──────────────────────────
        if (plan.RenderPlan is null || plan.RenderPlan.Decisions.Count != 3)
            failures.Add($"missing/invalid SceneRenderPlan in ExperiencePlan");
        if (plan.AssetSchedule is null || plan.AssetSchedule.Entries.Count == 0)
            failures.Add("missing/empty AssetReadinessSchedule");
        if (plan.IdentityChecks.Count != IntelSeedData.Identities.Count)
            failures.Add($"identity-checks mismatch: {plan.IdentityChecks.Count} vs {IntelSeedData.Identities.Count}");
        if (plan.IdentityChecks.Any(r => r.Verdict != IdentityVerdict.Accept))
            failures.Add("self-validated identities should all Accept");
        if (plan.MlPredictions.Count == 0)
            failures.Add("no ML predictions captured in plan");
        var heads = plan.MlPredictions.Select(p => p.Head).ToHashSet();
        if (heads.Count < 4)
            failures.Add($"expected all 4 decision heads represented; got {heads.Count} ({string.Join(",", heads)})");
        if (plan.Rationale.RuleHits.Count == 0)
            failures.Add("rationale.RuleHits is empty");
        if (string.IsNullOrWhiteSpace(plan.Rationale.DominantStrategy))
            failures.Add("rationale.DominantStrategy is blank");

        artefacts.Add($"experience:scenes={plan.Scenes.Count};heads={heads.Count};rules={plan.Rationale.RuleHits.Count};strategy={plan.Rationale.DominantStrategy}");

        // ── C. ETA — strict policy should require confirmation ────────────
        var eta = new HeuristicEtaEngine();
        var strict = eta.Estimate(plan, new EtaPolicy(
            ConfirmDurationThreshold: TimeSpan.FromSeconds(10),
            ConfirmCostThresholdUsd: 0.50m));
        if (strict.P50.TotalSeconds <= 0)
            failures.Add($"ETA P50 non-positive: {strict.P50.TotalSeconds}");
        if (strict.P90 < strict.P50)
            failures.Add($"ETA P90 ({strict.P90}) < P50 ({strict.P50})");
        if (strict.ConfirmationToken is null)
            failures.Add("strict policy should have produced a confirmation token");

        artefacts.Add($"eta:p50={strict.P50.TotalSeconds:0.0}s;p90={strict.P90.TotalSeconds:0.0}s;cost=${strict.CostUsd:0.00};confirm={(strict.ConfirmationToken is null ? "no" : "yes")}");

        // ── D. ETA — loose policy should NOT require confirmation ─────────
        var loose = eta.Estimate(plan, new EtaPolicy(
            ConfirmDurationThreshold: TimeSpan.FromHours(1),
            ConfirmCostThresholdUsd: 1000m));
        if (loose.ConfirmationToken is not null)
            failures.Add("loose policy unexpectedly produced a confirmation token");

        Done:
        sw.Stop();
        return Task.FromResult(new ScenarioResult(
            ScenarioId: Id,
            Success: failures.Count == 0,
            Duration: sw.Elapsed,
            Artefacts: artefacts,
            CostSnapshot: new CostSnapshot(0, 0, 0, 0, 0m),
            FailureReason: failures.Count == 0 ? null : string.Join(" | ", failures)));
    }
}
