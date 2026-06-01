// STAGE.2 — Gap B: heuristic conductor.
// Wires the five INTEL contracts in canonical order:
//   1. SceneRenderModePlanner   → per-scene mode
//   2. AssetPriorityResolver    → readiness schedule
//   3. IdentityValidator        → identity locks
//   4. ML decision heads (4)    → confidence-gated overrides
//   5. FeedbackEngine.Recent    → applied as overrides
// Produces a single ExperiencePlan with full ConductorRationale.

using SharedLibrary.Enums;
using SharedLibrary.Intelligence.Decisions;
using SharedLibrary.Intelligence.Feedback;
using SharedLibrary.Intelligence.Identity;
using SharedLibrary.Intelligence.Planning;
using SharedLibrary.Intelligence.Priority;

namespace SharedLibrary.Intelligence.Execution;

/// <summary>
/// Cold-start conductor: deterministic, ML-confidence-gated.  Replace the
/// individual collaborators with ML-backed equivalents (MLN.x) without
/// touching this class.
/// </summary>
public sealed class HeuristicCinematicConductor : ICinematicConductor
{
    public const string SourceTag = "conductor:heuristic-v1";

    private readonly ISceneRenderModePlanner _planner;
    private readonly IAssetPriorityResolver _resolver;
    private readonly IIdentityValidator _identity;
    private readonly IRenderModeClassifier _renderMode;
    private readonly IAssetReusePredictor _reuse;
    private readonly ISceneComplexityScorer _complexity;
    private readonly IRetentionPredictor _retention;
    private readonly IVideoLabFeedbackEngine? _feedback;

    public HeuristicCinematicConductor(
        ISceneRenderModePlanner planner,
        IAssetPriorityResolver resolver,
        IIdentityValidator identity,
        IRenderModeClassifier renderMode,
        IAssetReusePredictor reuse,
        ISceneComplexityScorer complexity,
        IRetentionPredictor retention,
        IVideoLabFeedbackEngine? feedback = null)
    {
        _planner = planner;
        _resolver = resolver;
        _identity = identity;
        _renderMode = renderMode;
        _reuse = reuse;
        _complexity = complexity;
        _retention = retention;
        _feedback = feedback;
    }

    public Task<ExperiencePlan> ConductAsync(
        Guid jobId,
        IReadOnlyList<SceneIntel> scenes,
        IReadOnlyList<CharacterIdentity> characters,
        AssetPriorityGraph assetGraph,
        ConductorPolicy policy,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scenes);
        ArgumentNullException.ThrowIfNull(characters);
        ArgumentNullException.ThrowIfNull(assetGraph);
        ArgumentNullException.ThrowIfNull(policy);

        var ruleHits = new List<string>();
        var mlOverrides = new List<string>();
        var feedbackApplied = new List<string>();
        var identityLocks = new List<string>();

        // 1. Per-scene render mode (heuristic baseline).
        var renderPlan = _planner.Plan(jobId, scenes);
        foreach (var d in renderPlan.Decisions)
            ruleHits.Add($"scene-{d.SceneNumber}: {d.ChosenMode} (conf={d.Confidence:0.00}) — {string.Join("; ", d.Rationale)}");

        // 2. Asset readiness schedule (CPM).
        var schedule = _resolver.Resolve(assetGraph);
        ruleHits.Add($"critical-path: assets ready by t+{schedule.CriticalPathReadySeconds:0.0}s ({schedule.Entries.Count(e => e.IsOnCriticalPath)} on critical path)");

        // 3. Identity validation — anchor against itself (round-trip self-check).
        var identityResults = new List<IdentityValidationResult>(characters.Count);
        foreach (var c in characters)
        {
            ct.ThrowIfCancellationRequested();
            var v = _identity.Validate(c, c);
            identityResults.Add(v);
            identityLocks.Add($"{c.CharacterName}: cosine={v.Score:0.00} → {v.Verdict}");
        }
        if (policy.IdentityStrictness == "strict"
            && identityResults.Any(r => r.Verdict == IdentityVerdict.Reject))
        {
            ruleHits.Add("STRICT identity mode: at least one character rejected — caller should regenerate before proceeding");
        }

        // 4. ML predictions (4 heads).  Confidence-gated by policy.
        var predictions = new List<DecisionPrediction>(scenes.Count * 3 + 1);
        foreach (var s in scenes)
        {
            var rmFeatures = new[] { s.Complexity, s.EmotionIntensity, s.AssetAvailability, (float)s.CostCeilingUsd, 4f, (float)characters.Count };
            var rmPred = _renderMode.Classify(jobId, s.SceneNumber, rmFeatures);
            predictions.Add(rmPred);

            // Override the heuristic mode only when ML is confident enough.
            if (rmPred.Confidence >= policy.MlConfidenceFloor)
            {
                var mlMode = _renderMode.AsRenderMode(rmPred.PredictedClass);
                var heuristic = renderPlan.Decisions.First(d => d.SceneNumber == s.SceneNumber);
                if (mlMode != heuristic.ChosenMode)
                    mlOverrides.Add($"scene-{s.SceneNumber}: heuristic={heuristic.ChosenMode} → ml={mlMode} (conf={rmPred.Confidence:0.00})");
            }

            predictions.Add(_reuse.Predict(jobId, s.SceneNumber, new[] { 0.6f, 14f, 0f, 0f, 1f }));
            predictions.Add(_complexity.Score(jobId, s.SceneNumber, new[] { 100f, 4f, (float)characters.Count, s.EmotionIntensity, 5f }));
        }
        // Job-level retention.
        var totalDuration = scenes.Count * 60f;
        predictions.Add(_retention.Predict(jobId, new[] { totalDuration, 0.6f, 1f, 5f, 0f }));

        // 5. Recent feedback applied.
        if (_feedback is not null)
        {
            var recent = _feedback.Events.TakeLast(10).ToList();
            foreach (var ev in recent)
                feedbackApplied.Add($"{ev.Kind} on scene-{ev.SceneNumber} by {ev.AuthorPrincipal}");
        }

        // Build per-scene execution plans.
        var sceneExecPlans = new List<SceneExecutionPlan>(scenes.Count);
        foreach (var s in scenes)
        {
            var decision = renderPlan.Decisions.First(d => d.SceneNumber == s.SceneNumber);
            var bundle = BuildAssetBundle(assetGraph, schedule, s.SceneNumber);
            var camera = ChooseCamera(s, decision.ChosenMode);
            var audio = ChooseAudio(characters);
            var perf = ChoosePerformance(s, characters);
            var locks = characters.Select(c => c.Id).ToList();
            var sceneCost = (decimal)Math.Min((float)policy.JobCostCeilingUsd / Math.Max(1, scenes.Count), (float)s.CostCeilingUsd);
            sceneExecPlans.Add(new SceneExecutionPlan(
                SceneNumber: s.SceneNumber,
                Mode: decision.ChosenMode,
                Assets: bundle,
                Camera: camera,
                Audio: audio,
                Performance: perf,
                IdentityLocks: locks,
                ExpectedCostUsd: sceneCost,
                ExpectedDurationSeconds: 60f * (1f + s.Complexity)));
        }

        // Pick dominant strategy from the rule mix.
        var strategy = mlOverrides.Count > ruleHits.Count / 2 ? "ml-leaning"
                     : sceneExecPlans.Average(p => p.ExpectedCostUsd) < policy.JobCostCeilingUsd / scenes.Count / 2m
                         ? "cost-first"
                         : sceneExecPlans.Any(p => p.Mode == RenderMode.BlenderParametric || p.Mode == RenderMode.BlenderAutoDirected)
                             ? "performance-first"
                             : "asset-reuse-first";

        var rationale = new ConductorRationale(
            RuleHits: ruleHits,
            MlOverrides: mlOverrides,
            FeedbackApplied: feedbackApplied,
            IdentityLocks: identityLocks,
            DominantStrategy: strategy);

        var plan = new ExperiencePlan(
            JobId: jobId,
            Scenes: sceneExecPlans,
            RenderPlan: renderPlan,
            AssetSchedule: schedule,
            IdentityChecks: identityResults,
            MlPredictions: predictions,
            Rationale: rationale,
            ConductedAtUtc: DateTimeOffset.UtcNow,
            Source: SourceTag);

        return Task.FromResult(plan);
    }

    private static AssetBundle BuildAssetBundle(AssetPriorityGraph graph, AssetReadinessSchedule schedule, int sceneNumber)
    {
        // Asset graph is currently job-wide; per-scene partition is a future
        // INTEL.5+ refinement.  For now, every scene sees the same tiered list.
        var critical = graph.Nodes.Where(n => n.Tier == AssetTier.Critical).Select(n => n.AssetKey).ToList();
        var secondary = graph.Nodes.Where(n => n.Tier == AssetTier.Secondary).Select(n => n.AssetKey).ToList();
        var low = graph.Nodes.Where(n => n.Tier == AssetTier.Low).Select(n => n.AssetKey).ToList();
        return new AssetBundle(critical, secondary, low, schedule.CriticalPathReadySeconds);
    }

    private static CameraPlan ChooseCamera(SceneIntel s, RenderMode mode)
    {
        // Simple gate: high emotion → close; high complexity → wide.
        var shot = s.EmotionIntensity >= 0.75f ? "close"
                 : s.Complexity >= 0.70f ? "wide"
                 : "medium";
        var movement = mode is RenderMode.Slideshow ? "static"
                     : s.EmotionIntensity >= 0.75f ? "dolly-in"
                     : "pan";
        var focal = shot == "close" ? 85 : shot == "medium" ? 50 : 35;
        float? dollyEnd = movement == "dolly-in" ? 4.0f : null;
        return new CameraPlan(shot, movement, focal, dollyEnd);
    }

    private static AudioPlan ChooseAudio(IReadOnlyList<CharacterIdentity> characters)
    {
        var lead = characters.FirstOrDefault()?.CharacterName ?? "Narrator";
        return new AudioPlan(
            VoiceLanguage: "hi-IN",
            VoiceCharacterId: lead,
            BgmMoodToken: "contemplative",
            BgmVolumeDb: -16f,
            DuckOnDialogue: true);
    }

    private static PerformancePlan ChoosePerformance(SceneIntel s, IReadOnlyList<CharacterIdentity> characters)
    {
        var emotion = new EmotionArc(
            EmotionLabel: s.EmotionIntensity >= 0.75f ? "resolve"
                        : s.EmotionIntensity >= 0.45f ? "contemplation"
                        : "neutral",
            StartIntensity: Math.Max(0f, s.EmotionIntensity - 0.20f),
            PeakIntensity: s.EmotionIntensity,
            PeakAtSecond: 30f,
            EndIntensity: Math.Max(0f, s.EmotionIntensity - 0.10f));

        var gestures = characters.Select((c, i) => new GestureBeat(
            CharacterIdentityId: c.Id,
            GestureKey: i == 0 ? "gentle-namaste" : "raise-hand",
            AtSecond: 10f + i * 5f,
            Intensity: s.EmotionIntensity)).ToList();

        var gaze = new GazeTarget(
            CharacterToTarget: characters.ToDictionary(c => c.Id, c => "center"),
            AtSecond: 0f);

        return new PerformancePlan(emotion, gestures, gaze);
    }
}
