// INTEL.2 — Scene-level render-mode planner (gap 2).
// Replaces the per-job RenderModePlanner with a per-scene vector decision:
// scene 1 might be 2.5D, scene 2 BlenderParametric, scene 3 Slideshow.

using SharedLibrary.Enums;

namespace SharedLibrary.Intelligence.Planning;

/// <summary>Per-scene signal bundle handed to the planner.</summary>
public sealed record SceneIntel(
    int SceneNumber,
    /// <summary>0..1 — script + motion + asset complexity score.</summary>
    float Complexity,
    /// <summary>0..1 — peak emotion intensity in the scene.</summary>
    float EmotionIntensity,
    /// <summary>0..1 — fraction of required assets already in the global library.</summary>
    float AssetAvailability,
    /// <summary>Per-scene cost ceiling in USD.</summary>
    decimal CostCeilingUsd,
    /// <summary>Optional override (e.g. director's hard pin).</summary>
    RenderMode? Pin = null);

/// <summary>One scene's chosen mode + provenance.</summary>
public sealed record SceneRenderModeDecision(
    int SceneNumber,
    RenderMode ChosenMode,
    /// <summary>0..1 — how confident the planner is in this pick.</summary>
    float Confidence,
    IReadOnlyList<string> Rationale);

/// <summary>Per-job vector of scene decisions.  Persisted to <c>intel.SceneRenderPlans</c>.</summary>
public sealed record SceneRenderPlan(
    Guid JobId,
    IReadOnlyList<SceneRenderModeDecision> Decisions,
    DateTimeOffset PlannedAtUtc)
{
    /// <summary>Convenience: dominant mode used for cost/perf reporting.</summary>
    public RenderMode Dominant => Decisions
        .GroupBy(d => d.ChosenMode)
        .OrderByDescending(g => g.Count())
        .First().Key;
}
