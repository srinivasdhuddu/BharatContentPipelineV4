// RM.5/RM.6 — heuristic implementation of IRenderEnginePlanner.
// Cold-start logic; the ML-backed MlRenderEnginePlanner lands at MLN.x and
// drops in via the same DI registration without touching VideoStageExecutor.
//
// Selection priority (first-match-wins):
//   1. UserOverride            → "user-override"           (confidence 1.00)
//   2. JobPreference           → "job-pref"                (confidence 0.95)
//   3. ML signal ≥ 0.40 floor  → "ml"                      (confidence = MlConfidence)
//   4. Complexity ≥ 0.75 + Blender healthy → BlenderAutoDirected ("complexity-gate", 0.70)
//   5. Blender queue degraded (≤ 0.30) and JobPreference was Blender → 2_5D fallback ("queue-health", 0.65)
//   6. Default                 → Parallax2_5D             (confidence 0.50)

using SharedLibrary.Enums;
using SharedLibrary.RenderEngines;
using SharedLibrary.RenderEngines.Blender;

namespace OrchestratorService.Services.Cinematic;

/// <summary>
/// RM.5/RM.6 — heuristic <see cref="IRenderEnginePlanner"/>.  Replaces the
/// hard-coded <c>useCinematic = renderMode.IsCinematic()</c> branch that
/// previously lived inline in <c>VideoStageExecutor</c>.
/// </summary>
public sealed class HeuristicRenderEnginePlanner : IRenderEnginePlanner
{
    private const float MlConfidenceFloor = 0.40f;
    private const float BlenderHealthyFloor = 0.50f;
    private const float BlenderDegradedCeiling = 0.30f;
    private const float ComplexityGateFloor = 0.75f;

    private readonly IBlenderQueueHealthProbe _blenderHealth;

    public HeuristicRenderEnginePlanner(IBlenderQueueHealthProbe blenderHealth)
    {
        _blenderHealth = blenderHealth;
    }

    public async Task<RenderModePlannerDecision> SelectAsync(
        RenderModePlannerInput input,
        CancellationToken ct)
    {
        // 1. User override wins — explicit intent always honored.
        if (input.UserOverride is RenderMode userMode)
        {
            return new RenderModePlannerDecision(
                Mode: userMode.Normalize(),
                Confidence: 1.00f,
                Rationale: $"user-override = {userMode}",
                Source: "user-override");
        }

        // 2. Job-level persisted preference (still treated as user intent).
        if (input.JobPreference is RenderMode jobMode && jobMode != RenderMode.Slideshow)
        {
            return new RenderModePlannerDecision(
                Mode: jobMode.Normalize(),
                Confidence: 0.95f,
                Rationale: $"job-preference = {jobMode}",
                Source: "job-pref");
        }

        // 3. ML signal — only when above confidence floor.
        if (input.MlSuggestion is RenderMode mlMode &&
            (input.MlConfidence ?? 0f) >= MlConfidenceFloor)
        {
            return new RenderModePlannerDecision(
                Mode: mlMode.Normalize(),
                Confidence: input.MlConfidence!.Value,
                Rationale: $"ml-suggestion = {mlMode} (conf={input.MlConfidence:F2})",
                Source: "ml");
        }

        // BL.8 — fill BlenderQueueHealth from the probe when caller didn't supply it.
        var blenderHealth = input.BlenderQueueHealth
            ?? await _blenderHealth.GetHealthAsync(ct).ConfigureAwait(false);

        // 4. High-complexity scenes earn auto-directed Blender — but only when
        //    the Blender queue is healthy enough to honor the SLA.
        if ((input.Complexity ?? 0f) >= ComplexityGateFloor &&
            blenderHealth >= BlenderHealthyFloor)
        {
            return new RenderModePlannerDecision(
                Mode: RenderMode.BlenderAutoDirected,
                Confidence: 0.70f,
                Rationale: $"complexity={input.Complexity:F2} ≥ {ComplexityGateFloor} & blender-health={blenderHealth:F2}",
                Source: "complexity-gate");
        }

        // 5. Blender queue degraded — graceful demotion if user wanted Blender.
        if (blenderHealth <= BlenderDegradedCeiling &&
            input.JobPreference is RenderMode pref &&
            (pref.HasFlag(RenderMode.BlenderParametric) || pref.HasFlag(RenderMode.BlenderAutoDirected)))
        {
            return new RenderModePlannerDecision(
                Mode: RenderMode.Parallax2_5D,
                Confidence: 0.65f,
                Rationale: $"blender-health={blenderHealth:F2} ≤ {BlenderDegradedCeiling}, demoted from {pref} → 2_5D",
                Source: "queue-health");
        }

        // 6. Default — slideshow stays the zero-regression default for jobs that
        //    didn't opt in.  Parallax2_5D becomes the default once Phase-2 ships
        //    its UI default (RM.8) — for now, mirror legacy behaviour.
        var defaultMode = (input.JobPreference is RenderMode jp) ? jp : RenderMode.Slideshow;
        return new RenderModePlannerDecision(
            Mode: defaultMode,
            Confidence: 0.50f,
            Rationale: $"default = {defaultMode} (no overrides, no ml signal, complexity={input.Complexity:F2})",
            Source: "default");
    }
}
