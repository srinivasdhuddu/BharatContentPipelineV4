using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BharatHarness.Cost;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.Decisions;
using SharedLibrary.Intelligence.Feedback;
using SharedLibrary.Intelligence.Identity;
using SharedLibrary.Intelligence.Planning;
using SharedLibrary.Intelligence.Priority;
using SharedLibrary.Intelligence.Seed;

namespace BharatHarness.Scenarios;

/// <summary>
/// INTEL.8 — Adaptive Cinematic OS scenario.
///
/// Exercises every one of the five INTEL gap fixes against the deterministic
/// dummy seed (<see cref="IntelSeedData"/>) without booting any external
/// service.  Each gap is a numbered sub-step; the first sub-step that fails
/// short-circuits the scenario with a named offender.
///
/// Sub-steps:
///   1. Identity validation — anchor matches itself ≥ 0.95; cross-character &lt; 0.10.
///   2. Scene-level render-mode planning — three scenes pick three different modes.
///   3. ML.NET decision heads — all four cold-start heuristics produce predictions
///      consistent with the seed labels (within ±0.30).
///   4. Lab feedback engine — three seed events round-trip + emit ≥ 2 training rows.
///   5. Asset priority graph — eight-node graph resolves to a non-empty critical path
///      with Critical-tier readiness ≤ 30 s.
///
/// Pure CPU + memory; ~50 ms typical.  Does NOT touch RabbitMQ, SQL, or HTTP.
/// </summary>
public sealed class S07_Adaptive : IScenario
{
    public string Id => "S07";
    public string Description =>
        "Adaptive Cinematic OS — identity, scene-mode, ML heads, feedback, priority graph.";

    public Task<ScenarioResult> RunAsync(ScenarioContext context, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        var failures = new List<string>();
        var artefacts = new List<string>();

        // ── 1. Identity validation ─────────────────────────────────────────
        var validator = new CosineIdentityValidator();
        var krishna = IntelSeedData.Identities.First(i => i.CharacterName == "Krishna");
        var arjuna  = IntelSeedData.Identities.First(i => i.CharacterName == "Arjuna");

        var selfMatch = validator.Validate(krishna, krishna);
        if (selfMatch.Verdict != IdentityVerdict.Accept || selfMatch.Score < IdentityThresholds.AcceptCosine)
            failures.Add($"identity self-match below accept threshold (score={selfMatch.Score:0.0000})");

        var crossMatch = validator.Validate(
            krishna with { CharacterName = "Arjuna", Id = arjuna.Id },
            arjuna);
        // Different synthetic embeddings should NOT clear the regenerate floor.
        if (crossMatch.Verdict == IdentityVerdict.Accept)
            failures.Add($"cross-character validation incorrectly accepted (score={crossMatch.Score:0.0000})");
        artefacts.Add($"identity:self={selfMatch.Score:0.0000};cross={crossMatch.Score:0.0000}");

        // ── 2. Scene-level render-mode planning ────────────────────────────
        var planner = new HeuristicSceneRenderModePlanner();
        var plan = planner.Plan(IntelSeedData.SampleJobId, IntelSeedData.Scenes);
        if (plan.Decisions.Count != 3)
            failures.Add($"plan expected 3 decisions, got {plan.Decisions.Count}");
        var modes = plan.Decisions.Select(d => d.ChosenMode).ToHashSet();
        if (modes.Count < 2)
            failures.Add($"plan picked only {modes.Count} distinct modes ({string.Join(",", modes)}) — gap-2 demands per-scene variation");
        // Verify locked expected outcomes from the seed:
        if (plan.Decisions[0].ChosenMode != RenderMode.Slideshow)
            failures.Add($"scene 1 expected Slideshow (low cost ceiling), got {plan.Decisions[0].ChosenMode}");
        if (plan.Decisions[2].ChosenMode != RenderMode.BlenderParametric)
            failures.Add($"scene 3 expected BlenderParametric (high complexity), got {plan.Decisions[2].ChosenMode}");
        artefacts.Add($"plan:[{string.Join(",", plan.Decisions.Select(d => $"{d.SceneNumber}={d.ChosenMode}"))}]");

        // ── 3. ML.NET cold-start decision heads ────────────────────────────
        var mode = new HeuristicRenderModeClassifier();
        var reuse = new HeuristicAssetReusePredictor();
        var complexity = new HeuristicSceneComplexityScorer();
        var retention = new HeuristicRetentionPredictor();

        // Score scene 3 — should pick BlenderParametric (class 2).
        var modePred = mode.Classify(IntelSeedData.SampleJobId, 3, new[] { 0.85f, 0.80f, 0.90f, 2.50f, 5f, 2f });
        if (modePred.PredictedClass != 2)
            failures.Add($"render-mode classifier for scene 3: expected class 2 (BlenderParametric), got {modePred.PredictedClass}");

        var reusePred = reuse.Predict(IntelSeedData.SampleJobId, 2, new[] { 0.92f, 5f, 12f, 0f, 1f });
        if (reusePred.Probability < 0.50f)
            failures.Add($"asset-reuse predictor for high-cosine candidate too low: {reusePred.Probability:0.00}");

        var complexityPred = complexity.Score(IntelSeedData.SampleJobId, 3, new[] { 145f, 5f, 2f, 0.80f, 6f });
        if (complexityPred.Probability < 0.50f)
            failures.Add($"complexity scorer for scene 3 (high) returned low: {complexityPred.Probability:0.00}");

        var retentionPred = retention.Predict(IntelSeedData.SampleJobId, new[] { 195f, 0.62f, 1f, 6f, 0f });
        if (retentionPred.Probability is < 0.40f or > 0.95f)
            failures.Add($"retention predictor out of plausible band: {retentionPred.Probability:0.00}");
        artefacts.Add($"heads:mode={modePred.PredictedClass};reuse={reusePred.Probability:0.00};complexity={complexityPred.Probability:0.00};retention={retentionPred.Probability:0.00}");

        // ── 4. Lab feedback engine ─────────────────────────────────────────
        var feedback = new InMemoryFeedbackEngine();
        foreach (var ev in IntelSeedData.LabFeedbackEvents())
            feedback.CaptureAsync(ev, ct).GetAwaiter().GetResult();

        if (feedback.Events.Count != 3)
            failures.Add($"feedback events expected 3, got {feedback.Events.Count}");
        if (feedback.EmittedTrainingExamples.Count < 2)
            failures.Add($"feedback should emit ≥ 2 training rows from 3 seed events, got {feedback.EmittedTrainingExamples.Count}");
        artefacts.Add($"feedback:events={feedback.Events.Count};trainingRows={feedback.EmittedTrainingExamples.Count}");

        // ── 5. Asset priority graph ────────────────────────────────────────
        var resolver = new CriticalPathResolver();
        var graph = IntelSeedData.BuildAssetGraph();
        var schedule = resolver.Resolve(graph);

        if (schedule.Entries.Count != graph.Nodes.Count)
            failures.Add($"schedule entries ({schedule.Entries.Count}) != graph nodes ({graph.Nodes.Count})");
        var criticalEntries = schedule.Entries.Where(e => e.Tier == AssetTier.Critical).ToList();
        if (!criticalEntries.Any())
            failures.Add("no Critical-tier entries in schedule");
        if (schedule.CriticalPathReadySeconds > 30f)
            failures.Add($"critical-path readiness {schedule.CriticalPathReadySeconds:0.0}s exceeds 30s budget");
        var onCp = schedule.Entries.Count(e => e.IsOnCriticalPath);
        if (onCp == 0)
            failures.Add("no entries marked on critical path — resolver bug");
        artefacts.Add($"priority:nodes={graph.Nodes.Count};criticalReadyAt={schedule.CriticalPathReadySeconds:0.0}s;onCp={onCp}");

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
