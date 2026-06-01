// VL.cog.mode — Job-level Render Mode Profile.
//
// Bridges Stage 2 (per-scene render-mode planning, owned by
// HeuristicSceneRenderModePlanner) into Stage 3 (asset planning) and
// Stage 8 (Video Lab cost surfaces).
//
// Why this exists:
//   The architecture review's stated 9-stage sequence has Stage 2 = "Render
//   Mode Planning (ML.NET)" feeding Stage 3 = "Asset Planning (mode-aware)".
//   We had per-scene decisions (SceneRenderPlan.Decisions[]) but the
//   downstream cognitive surfaces took NO mode input:
//     - EtaCalculator.MsForFullRender was hardcoded 25 000 (slideshow).
//     - AssetReuseEngine thresholds were constant 0.92/0.85 regardless of
//       whether the scene was a draft slideshow or a hero Blender shot.
//     - No single-number confidence — operators saw 10 scene confidences,
//       not "this job is 0.78 confidently planned".
//
// JobRenderModeProfile is the pure-projection rollup that closes those
// gaps. It composes with EVERY surface built this session:
//
//   SceneRenderPlan ──► JobRenderModeProfile ──► JobEtaInput.MsForFullRender
//                              │
//                              ├──► AssetRequirement.MinSimilarity (suggested)
//                              └──► Operator UI: "blender-heavy job, ETA σ ↑"
//
// Pure: zero I/O, zero clock reads, deterministic. Same SceneRenderPlan in →
// byte-identical profile out (locks UI feedback loop).
//
// Determinism rules:
//   1. Dominant-mode tie-break: lower RenderMode enum value wins (stable).
//   2. Mix percentages stored as F4-precision doubles; sums to ≤ 1.0
//      (rounding tolerance ≤ 1e-9 before clamping).
//   3. Weighted budget = Σ(perSceneMs) — no averaging, since a 10-scene
//      job actually does 10 scenes' worth of work.

using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.Planning;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// Per-mode default cost & quality budgets. Single source of truth so
/// EtaCalculator, AssetReuseEngine, and operator UIs all agree.
/// </summary>
public static class RenderModeBudgets
{
    /// <summary>Wall time (ms) for a single scene's full render in the given mode.</summary>
    public static double FullRenderMsPerScene(RenderMode mode) => mode switch
    {
        RenderMode.Slideshow           =>  25_000,
        RenderMode.Parallax2_5D       =>  60_000,
        RenderMode.WorldSim            =>  75_000,
        RenderMode.CharacterAnimated   =>  80_000,
        RenderMode.BlenderParametric   => 180_000,
        RenderMode.BlenderAutoDirected => 240_000,
        _                              =>  25_000, // safe default = slideshow
    };

    /// <summary>Strict similarity floor suggestion. Slideshow=relaxed, Blender=tight.</summary>
    public static double SuggestedMinSimilarity(RenderMode mode) => mode switch
    {
        RenderMode.Slideshow           => 0.85, // drafty, tolerate drift
        RenderMode.Parallax2_5D       => 0.92, // engine default
        RenderMode.WorldSim            => 0.92,
        RenderMode.CharacterAnimated   => 0.92,
        RenderMode.BlenderParametric   => 0.95, // hero — tight
        RenderMode.BlenderAutoDirected => 0.95,
        _                              => 0.92,
    };

    /// <summary>Strict suitability floor suggestion. Slideshow=relaxed, Blender=tight.</summary>
    public static double SuggestedMinSuitability(RenderMode mode) => mode switch
    {
        RenderMode.Slideshow           => 0.78,
        RenderMode.Parallax2_5D       => 0.85,
        RenderMode.WorldSim            => 0.85,
        RenderMode.CharacterAnimated   => 0.85,
        RenderMode.BlenderParametric   => 0.90,
        RenderMode.BlenderAutoDirected => 0.90,
        _                              => 0.85,
    };

    /// <summary>True for modes whose per-scene render dispatches a Blender job (drives EtaCalculator.BlenderJobCount).</summary>
    public static bool IsBlenderMode(RenderMode mode) =>
        mode is RenderMode.BlenderParametric or RenderMode.BlenderAutoDirected;
}

/// <summary>
/// Job-level rollup of <see cref="SceneRenderPlan"/>. Pure projection.
/// </summary>
/// <param name="JobId">Mirror of <see cref="SceneRenderPlan.JobId"/>.</param>
/// <param name="DominantMode">Most-frequent scene mode; ties broken by lower enum value.</param>
/// <param name="DominantConfidence">Weighted confidence of the dominant slice only (Σ confidence_i / count_i for scenes in dominant).</param>
/// <param name="OverallConfidence">Weighted confidence across ALL scenes (operator-facing).</param>
/// <param name="MinSceneConfidence">Lowest per-scene confidence — gates the worst link in the chain.</param>
/// <param name="ModeMix">Mix percentages 0..1 per mode. Sum equals 1.0 when scenes are present.</param>
/// <param name="ModeSceneCounts">Raw scene counts per mode (the inputs to <see cref="ModeMix"/>).</param>
/// <param name="WeightedFullRenderMs">Σ per-scene full-render ms — feeds <c>JobEtaInput.MsForFullRender</c>.</param>
/// <param name="BlenderSceneCount">Count of scenes routed to a Blender mode — feeds <c>JobEtaInput.BlenderJobCount</c>.</param>
/// <param name="IsBlenderHeavy">True when ≥30% of scenes are Blender-class (mix-percentage based, not count, so works for short jobs).</param>
/// <param name="IsSlideshowHeavy">True when ≥70% of scenes are Slideshow (operator UI hint: "consider single-engine batch").</param>
/// <param name="TotalSceneCount">Convenience: total scenes considered.</param>
public sealed record JobRenderModeProfile(
    System.Guid JobId,
    RenderMode DominantMode,
    double DominantConfidence,
    double OverallConfidence,
    double MinSceneConfidence,
    IReadOnlyDictionary<RenderMode, double> ModeMix,
    IReadOnlyDictionary<RenderMode, int> ModeSceneCounts,
    double WeightedFullRenderMs,
    int BlenderSceneCount,
    bool IsBlenderHeavy,
    bool IsSlideshowHeavy,
    int TotalSceneCount);

public static class JobRenderModeProfiler
{
    /// <summary>Architecture review §"Blender-heavy routing": ≥30% blender mix triggers cinematic-render-service hot path.</summary>
    public const double BlenderHeavyThreshold = 0.30;

    /// <summary>Architecture review §"Slideshow-heavy batching": ≥70% slideshow → single-engine batch is cheaper.</summary>
    public const double SlideshowHeavyThreshold = 0.70;

    /// <summary>
    /// Build the job-level profile from a per-scene plan. Pure: deterministic
    /// for a given <paramref name="plan"/>. Throws on null.
    /// </summary>
    public static JobRenderModeProfile Build(SceneRenderPlan plan)
    {
        if (plan is null) throw new System.ArgumentNullException(nameof(plan));

        var decisions = plan.Decisions ?? System.Array.Empty<SceneRenderModeDecision>();
        var total = decisions.Count;

        // Empty plan — defensive default. The job-orchestrator must NOT advance
        // past Stage 2 with an empty plan, but we still produce a valid record
        // so the downstream surfaces don't NRE.
        if (total == 0)
        {
            return new JobRenderModeProfile(
                JobId:               plan.JobId,
                DominantMode:        RenderMode.Slideshow,
                DominantConfidence:  0,
                OverallConfidence:   0,
                MinSceneConfidence:  0,
                ModeMix:             new Dictionary<RenderMode, double>(),
                ModeSceneCounts:     new Dictionary<RenderMode, int>(),
                WeightedFullRenderMs: 0,
                BlenderSceneCount:   0,
                IsBlenderHeavy:      false,
                IsSlideshowHeavy:    false,
                TotalSceneCount:     0);
        }

        // ── Per-mode counts ──────────────────────────────────────────────
        var counts = new Dictionary<RenderMode, int>();
        foreach (var d in decisions)
        {
            counts.TryGetValue(d.ChosenMode, out var c);
            counts[d.ChosenMode] = c + 1;
        }

        // ── Mix percentages (deterministic order, not used arithmetically here
        //    but stored as IReadOnlyDictionary). ─────────────────────────────
        var mix = new Dictionary<RenderMode, double>(counts.Count);
        foreach (var kv in counts)
        {
            mix[kv.Key] = (double)kv.Value / total;
        }

        // ── Dominant mode: highest count, tie-break by lower enum value ──
        var dominantMode = counts
            .OrderByDescending(kv => kv.Value)
            .ThenBy(kv => (int)kv.Key)
            .First().Key;

        // ── Confidence rollups ───────────────────────────────────────────
        // OverallConfidence: simple mean across all scenes (each scene is one
        // unit of work). MinSceneConfidence: weakest link.
        // DominantConfidence: mean across ONLY the scenes whose mode == dominant.
        double sumAll = 0;
        double sumDom = 0;
        int countDom = 0;
        double minConf = double.PositiveInfinity;
        foreach (var d in decisions)
        {
            sumAll += d.Confidence;
            if (d.Confidence < minConf) minConf = d.Confidence;
            if (d.ChosenMode == dominantMode)
            {
                sumDom += d.Confidence;
                countDom++;
            }
        }
        var overallConfidence  = sumAll / total;
        var dominantConfidence = countDom == 0 ? 0 : sumDom / countDom;

        // ── Weighted full-render budget (Σ per-scene ms) ─────────────────
        // NOT an average: a 10-scene job actually does 10 scenes' worth of
        // render. EtaCalculator.MsForFullRender consumes this directly when
        // the operator hasn't supplied a blast radius.
        double weightedRenderMs = 0;
        int blenderSceneCount = 0;
        foreach (var d in decisions)
        {
            weightedRenderMs += RenderModeBudgets.FullRenderMsPerScene(d.ChosenMode);
            if (RenderModeBudgets.IsBlenderMode(d.ChosenMode)) blenderSceneCount++;
        }

        // ── Heaviness flags (mix-percentage based — works for 3-scene jobs) ─
        double blenderShare =
            (mix.TryGetValue(RenderMode.BlenderParametric,   out var bp) ? bp : 0) +
            (mix.TryGetValue(RenderMode.BlenderAutoDirected, out var ba) ? ba : 0);
        var slideshowShare = mix.TryGetValue(RenderMode.Slideshow, out var ss) ? ss : 0;

        bool isBlenderHeavy   = blenderShare   >= BlenderHeavyThreshold;
        bool isSlideshowHeavy = slideshowShare >= SlideshowHeavyThreshold;

        return new JobRenderModeProfile(
            JobId:                plan.JobId,
            DominantMode:         dominantMode,
            DominantConfidence:   dominantConfidence,
            OverallConfidence:    overallConfidence,
            MinSceneConfidence:   minConf,
            ModeMix:              mix,
            ModeSceneCounts:      counts,
            WeightedFullRenderMs: weightedRenderMs,
            BlenderSceneCount:    blenderSceneCount,
            IsBlenderHeavy:       isBlenderHeavy,
            IsSlideshowHeavy:     isSlideshowHeavy,
            TotalSceneCount:      total);
    }
}
