// STAGE.1 — Gap A (job-level aggregate over SceneExecutionPlan).
// Conductor's single output; carries the full per-job decision + rationale.

using SharedLibrary.Intelligence.Decisions;
using SharedLibrary.Intelligence.Identity;
using SharedLibrary.Intelligence.Planning;
using SharedLibrary.Intelligence.Priority;

namespace SharedLibrary.Intelligence.Execution;

/// <summary>
/// Job-level aggregate produced by <c>ICinematicConductor.ConductAsync</c>.
/// Bundles every INTEL contract output plus a structured rationale.
/// </summary>
public sealed record ExperiencePlan(
    Guid JobId,
    IReadOnlyList<SceneExecutionPlan> Scenes,
    SceneRenderPlan RenderPlan,                            // INTEL.2
    AssetReadinessSchedule AssetSchedule,                  // INTEL.5
    IReadOnlyList<IdentityValidationResult> IdentityChecks,// INTEL.1
    IReadOnlyList<DecisionPrediction> MlPredictions,       // INTEL.3 (4 heads)
    ConductorRationale Rationale,
    DateTimeOffset ConductedAtUtc,
    /// <summary>Provenance: "conductor:heuristic-v1" | "conductor:ml-v{n}".</summary>
    string Source);

/// <summary>Auditable "why" for every conductor decision.</summary>
public sealed record ConductorRationale(
    /// <summary>Heuristic gates that fired ("scene-1 cost &lt;$0.50 → Slideshow").</summary>
    IReadOnlyList<string> RuleHits,
    /// <summary>ML predictions that overrode heuristic ("scene-3 RenderModeClassifier conf=0.82").</summary>
    IReadOnlyList<string> MlOverrides,
    /// <summary>Recent lab feedback applied ("PinRenderMode from prior job j-9234").</summary>
    IReadOnlyList<string> FeedbackApplied,
    /// <summary>Identity verdicts ("Hero(face=0.97) Accept; Companion(face=0.91) RegenerateRequested").</summary>
    IReadOnlyList<string> IdentityLocks,
    /// <summary>"performance-first" | "cost-first" | "asset-reuse-first".</summary>
    string DominantStrategy);

/// <summary>Knobs the caller passes to <c>ConductAsync</c>.</summary>
public sealed record ConductorPolicy(
    decimal JobCostCeilingUsd,
    /// <summary>0..1 — how aggressively to reuse over generate (1 = always reuse if score ≥ threshold).</summary>
    float AssetReuseAggressiveness,
    /// <summary>"strict" rejects below 0.95 cosine; "lenient" accepts ≥ 0.85 with regenerate flag.</summary>
    string IdentityStrictness,
    /// <summary>Confidence floor below which ML predictions yield to heuristic.</summary>
    float MlConfidenceFloor)
{
    public static ConductorPolicy Default => new(
        JobCostCeilingUsd: 5.00m,
        AssetReuseAggressiveness: 0.70f,
        IdentityStrictness: "strict",
        MlConfidenceFloor: 0.40f);
}
