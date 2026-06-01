// RM.5 (formal wrapper) — selects which RenderMode a given job/scene should use.
// Phase-2 chokepoint between user-intent + ML predictions + queue health.
//
// Returns a *decision* (Mode + rationale + confidence + provenance source) so
// downstream code logs, audits, and ML-trains on the same payload.  The actual
// IRenderEngine resolution (mode → engine instance) happens inside the engine
// host (CinematicRenderService).  Orchestrator only needs the *mode*.

using SharedLibrary.Enums;

namespace SharedLibrary.RenderEngines;

/// <summary>
/// RM.5 — render-mode planner. Single decision surface for choosing which of
/// the four <see cref="IRenderEngine"/> implementations a job should target.
/// </summary>
public interface IRenderEnginePlanner
{
    /// <summary>
    /// Pick a <see cref="RenderMode"/> for the given job/scene context.
    /// Pure function — must not perform I/O beyond reading registered services.
    /// </summary>
    Task<RenderModePlannerDecision> SelectAsync(
        RenderModePlannerInput input,
        CancellationToken ct);
}

/// <summary>
/// Inputs to <see cref="IRenderEnginePlanner.SelectAsync"/>.
/// </summary>
public sealed record RenderModePlannerInput(
    Guid JobId,
    int? SceneNumber,
    /// <summary>Explicit user choice from job-create form (highest priority).</summary>
    RenderMode? UserOverride,
    /// <summary>The job's persisted <c>RenderModes</c> (legacy; same priority as UserOverride).</summary>
    RenderMode? JobPreference,
    /// <summary>ML head 1 prediction (RenderModeClassifier).  Null = no ML signal.</summary>
    RenderMode? MlSuggestion,
    /// <summary>0..1 — confidence of the ML signal (ignored when below floor).</summary>
    float? MlConfidence,
    /// <summary>0..1 — Blender queue health (1 = healthy, 0 = saturated/down).</summary>
    float? BlenderQueueHealth,
    /// <summary>0..1 — scene complexity from INTEL.3 head 0 (chars × novelty).</summary>
    float? Complexity);

/// <summary>
/// Output of <see cref="IRenderEnginePlanner.SelectAsync"/>.
/// </summary>
public sealed record RenderModePlannerDecision(
    RenderMode Mode,
    /// <summary>0..1 — confidence in this decision.</summary>
    float Confidence,
    /// <summary>Auditable "why" string for logs and the rationale ledger.</summary>
    string Rationale,
    /// <summary>"user-override" | "job-pref" | "ml" | "complexity-gate" | "queue-health" | "default".</summary>
    string Source);
