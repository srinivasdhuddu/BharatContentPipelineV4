using SharedLibrary.Enums;

namespace SharedLibrary.Intelligence.Planning;

/// <summary>
/// INTEL.2 — scene-level render-mode planner.  Concrete ML.NET impl
/// (<c>MlSceneRenderModePlanner</c>) lands at MLN.x.
/// </summary>
public interface ISceneRenderModePlanner
{
    SceneRenderPlan Plan(Guid jobId, IReadOnlyList<SceneIntel> scenes);
}

/// <summary>
/// Deterministic decision-tree planner — the cold-start before MLN.x kicks
/// in.  Hand-coded gates exactly match the table in
/// <c>docs/scene-render-planning.md §3</c>.  Every gate is overridable by a
/// <see cref="SceneIntel.Pin"/>.
/// </summary>
public sealed class HeuristicSceneRenderModePlanner : ISceneRenderModePlanner
{
    public SceneRenderPlan Plan(Guid jobId, IReadOnlyList<SceneIntel> scenes)
    {
        ArgumentNullException.ThrowIfNull(scenes);
        var decisions = new List<SceneRenderModeDecision>(scenes.Count);

        foreach (var s in scenes)
        {
            if (s.Pin is { } pin)
            {
                decisions.Add(new SceneRenderModeDecision(
                    s.SceneNumber, pin, 1.0f,
                    new[] { "director-pin honoured" }));
                continue;
            }

            // Decision tree — see docs/scene-render-planning.md §3.
            // 1. Low cost ceiling → Slideshow.
            // 2. High emotion + low asset availability → BlenderAutoDirected (procedural fills).
            // 3. High complexity + assets ready → BlenderParametric.
            // 4. Otherwise → Parallax2_5D.
            RenderMode mode;
            float confidence;
            var reasons = new List<string>();

            if (s.CostCeilingUsd < 0.50m)
            {
                mode = RenderMode.Slideshow; confidence = 0.85f;
                reasons.Add($"cost-ceiling ${s.CostCeilingUsd:0.00} < $0.50 → Slideshow");
            }
            else if (s.EmotionIntensity >= 0.75f && s.AssetAvailability < 0.40f)
            {
                mode = RenderMode.BlenderAutoDirected; confidence = 0.80f;
                reasons.Add($"emotion={s.EmotionIntensity:0.00} ≥ 0.75 + asset-avail={s.AssetAvailability:0.00} < 0.40 → BlenderAutoDirected (procedural)");
            }
            else if (s.Complexity >= 0.70f && s.AssetAvailability >= 0.70f)
            {
                mode = RenderMode.BlenderParametric; confidence = 0.78f;
                reasons.Add($"complexity={s.Complexity:0.00} ≥ 0.70 + asset-avail={s.AssetAvailability:0.00} ≥ 0.70 → BlenderParametric");
            }
            else
            {
                mode = RenderMode.Parallax2_5D; confidence = 0.70f;
                reasons.Add("default → Parallax2_5D (balanced cost/quality)");
            }

            decisions.Add(new SceneRenderModeDecision(s.SceneNumber, mode, confidence, reasons));
        }

        return new SceneRenderPlan(jobId, decisions, DateTimeOffset.UtcNow);
    }
}
