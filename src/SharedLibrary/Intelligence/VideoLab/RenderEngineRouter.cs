// VL.cog.route — Render Engine Router (Phase A4 cognitive surface).
//
// Critic's review explicitly called this out as the missing piece:
//
//     "Without this:
//        ❌ Asset pipeline generates wrong assets
//        ❌ Blender never properly integrates
//        ❌ System stays '2.5D only'"
//
// Bridges Stage 2 (mode planning) → Stage 7 (engine dispatch). Today the
// chain is:
//
//     SceneRenderPlan ──► JobRenderModeProfile ──► ??? ──► IRenderEngine instance
//
// The "???" was filled implicitly inside CinematicRenderService — opaque to
// SharedLibrary, untestable as a pure surface, no fallback semantics, no
// sync/async split. This file is the explicit cognitive bridge.
//
// What it does:
//   1. Takes the per-scene mode plan + a registry of engine *capabilities*
//      (declarative, not instances — engines tell the router "I handle these
//      modes, I'm async/sync, my health is X").
//   2. Per scene, picks the highest-preference engine that:
//        a) lists the chosen mode in SupportedModes
//        b) is healthy (IsHealthy == true)
//        c) hasn't blown its concurrency budget (RunningJobCount < MaxConcurrentJobs)
//   3. If no native engine fits, walks the FALLBACK chain — caller-supplied
//      mode-degradation policy (e.g. "Blender unavailable → Parallax2_5D").
//   4. Flags Blender modes (and any engine declared IsAsyncWorker) for the
//      separate async-worker dispatch path the critic insisted on.
//   5. Exposes UnroutableSceneNumbers when even fallback fails — the
//      orchestrator surfaces this to the operator instead of silently
//      shipping a degraded result.
//
// Pure: no I/O, no clock reads, no allocation per call beyond the result.
// Determinism: same (profile, capabilities, policy) → byte-identical plan.
// Composes with:
//   - JobRenderModeProfile (input)
//   - JobLifecycleCoordinator (Stage 7 evidence: when IsFullyRoutable=true,
//     Stage 6 → 7 advances; otherwise the job blocks at RenderIRBuilt with
//     UnroutableSceneNumbers in the reason string).
//   - JobEtaInput.BlenderJobCount (consumes AsyncWorkerSceneCount).

using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Enums;
using SharedLibrary.Intelligence.Planning;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>
/// Declarative engine capability — what this engine claims to handle. Not an
/// engine instance: pure data so the router can reason without I/O.
/// </summary>
/// <param name="EngineId">Stable identifier (e.g. "ffmpeg-2.5d", "blender-parametric").</param>
/// <param name="SupportedModes">Modes this engine renders natively.</param>
/// <param name="IsAsyncWorker">
/// True when dispatch must hop a queue (Blender, long-running GPU). False for
/// in-process synchronous engines (slideshow shotstack, ffmpeg 2.5D).
/// Critic's rule §"Blender NEVER inside main pipeline": a routing plan that
/// assigns an async-worker engine MUST also flag the scene async.
/// </param>
/// <param name="MaxConcurrentJobs">Hard ceiling on concurrent assignments.</param>
/// <param name="RunningJobCount">Caller-supplied current count.</param>
/// <param name="IsHealthy">Caller-supplied health flag (queue depth, GPU temp, last-error timestamp roll-up).</param>
/// <param name="Preference">Tie-break weight when multiple engines support the same mode (higher wins).</param>
public sealed record RenderEngineCapability(
    string EngineId,
    IReadOnlyList<RenderMode> SupportedModes,
    bool IsAsyncWorker,
    int MaxConcurrentJobs,
    int RunningJobCount,
    bool IsHealthy,
    int Preference = 0);

/// <summary>
/// Caller-supplied fallback policy: when no engine handles the chosen mode,
/// what's the next-best mode we should retry the route with? Returning null
/// means "no further fallback — mark unroutable".
/// </summary>
public delegate RenderMode? RenderModeFallbackPolicy(RenderMode failedMode);

/// <summary>One scene's routing verdict.</summary>
/// <param name="SceneNumber">Scene as planned by SceneRenderModePlanner.</param>
/// <param name="OriginalMode">What the planner asked for.</param>
/// <param name="EffectiveMode">What the router actually routed (== OriginalMode unless fallback fired).</param>
/// <param name="EngineId">Chosen engine id, or null when unroutable.</param>
/// <param name="IsAsyncWorker">Mirrored from the chosen engine's capability.</param>
/// <param name="UsedFallback">True when EffectiveMode != OriginalMode.</param>
/// <param name="Reason">Operator-readable one-liner.</param>
public sealed record SceneEngineAssignment(
    int SceneNumber,
    RenderMode OriginalMode,
    RenderMode EffectiveMode,
    string? EngineId,
    bool IsAsyncWorker,
    bool UsedFallback,
    string Reason);

/// <summary>Per-engine batch rollup, sorted by EngineId for determinism.</summary>
public sealed record EngineBatchCount(string EngineId, int SceneCount, bool IsAsyncWorker);

/// <summary>The complete routing plan.</summary>
public sealed record RenderEngineRoutingPlan(
    Guid JobId,
    IReadOnlyList<SceneEngineAssignment> Assignments,
    IReadOnlyList<EngineBatchCount> Batches,
    int AsyncWorkerSceneCount,
    int SyncSceneCount,
    int FallbackSceneCount,
    IReadOnlyList<int> UnroutableSceneNumbers,
    bool IsFullyRoutable);

public static class RenderEngineRouter
{
    /// <summary>Default fallback: degrade Blender → Parallax2_5D → Slideshow → none.</summary>
    public static RenderMode? DefaultFallbackPolicy(RenderMode failed) => failed switch
    {
        RenderMode.BlenderAutoDirected => RenderMode.BlenderParametric,
        RenderMode.BlenderParametric   => RenderMode.Parallax2_5D,
        RenderMode.WorldSim            => RenderMode.Parallax2_5D,
        RenderMode.CharacterAnimated   => RenderMode.Parallax2_5D,
        RenderMode.Parallax2_5D       => RenderMode.Slideshow,
        _ => null,
    };

    public static RenderEngineRoutingPlan Plan(
        JobRenderModeProfile profile,
        SceneRenderPlan scenePlan,
        IReadOnlyList<RenderEngineCapability> capabilities,
        RenderModeFallbackPolicy? fallbackPolicy = null)
    {
        if (profile is null)        throw new ArgumentNullException(nameof(profile));
        if (scenePlan is null)      throw new ArgumentNullException(nameof(scenePlan));
        if (capabilities is null)   throw new ArgumentNullException(nameof(capabilities));

        fallbackPolicy ??= DefaultFallbackPolicy;

        var assignments  = new List<SceneEngineAssignment>(scenePlan.Decisions?.Count ?? 0);
        var unroutable   = new List<int>();
        var asyncCount   = 0;
        var syncCount    = 0;
        var fallbackUsed = 0;

        // We mutate a working copy of running-job counts so a single Plan()
        // call respects per-engine concurrency budgets across scenes.
        var workingCounts = capabilities.ToDictionary(c => c.EngineId, c => c.RunningJobCount);

        foreach (var d in scenePlan.Decisions ?? Array.Empty<SceneRenderModeDecision>())
        {
            var attempt = d.ChosenMode;
            string? chosenEngineId = null;
            bool chosenAsync = false;
            bool usedFallback = false;
            string reason;
            RenderMode effectiveMode = attempt;

            // Walk the fallback chain. Bound at 8 hops to defeat any caller
            // that supplies a cyclic policy.
            for (int hop = 0; hop < 8; hop++)
            {
                var pick = PickEngineForMode(attempt, capabilities, workingCounts);
                if (pick is not null)
                {
                    chosenEngineId = pick.EngineId;
                    chosenAsync    = pick.IsAsyncWorker;
                    effectiveMode  = attempt;
                    workingCounts[pick.EngineId] = workingCounts[pick.EngineId] + 1;
                    break;
                }
                // No engine for this mode — try fallback.
                var next = fallbackPolicy(attempt);
                if (next is null) break;
                if (next.Value == attempt) break; // policy didn't actually change anything
                attempt = next.Value;
                usedFallback = true;
            }

            if (chosenEngineId is null)
            {
                unroutable.Add(d.SceneNumber);
                reason = $"unroutable: no healthy engine handles {d.ChosenMode} (fallback chain exhausted)";
                assignments.Add(new SceneEngineAssignment(
                    d.SceneNumber, d.ChosenMode, d.ChosenMode, null,
                    IsAsyncWorker: false, UsedFallback: usedFallback, Reason: reason));
                continue;
            }

            if (chosenAsync) asyncCount++; else syncCount++;
            if (usedFallback) fallbackUsed++;

            reason = usedFallback
                ? $"routed via fallback {d.ChosenMode} → {effectiveMode} on engine '{chosenEngineId}'"
                  + (chosenAsync ? " (async worker)" : " (sync)")
                : $"routed natively to engine '{chosenEngineId}' for {effectiveMode}"
                  + (chosenAsync ? " (async worker)" : " (sync)");

            assignments.Add(new SceneEngineAssignment(
                d.SceneNumber, d.ChosenMode, effectiveMode, chosenEngineId,
                IsAsyncWorker: chosenAsync, UsedFallback: usedFallback, Reason: reason));
        }

        // Roll up per-engine batch counts. Stable sort by EngineId.
        var batches = assignments
            .Where(a => a.EngineId is not null)
            .GroupBy(a => a.EngineId!)
            .Select(g => new EngineBatchCount(
                EngineId:      g.Key,
                SceneCount:    g.Count(),
                IsAsyncWorker: g.First().IsAsyncWorker))
            .OrderBy(b => b.EngineId, StringComparer.Ordinal)
            .ToArray();

        return new RenderEngineRoutingPlan(
            JobId:                  profile.JobId,
            Assignments:            assignments,
            Batches:                batches,
            AsyncWorkerSceneCount:  asyncCount,
            SyncSceneCount:         syncCount,
            FallbackSceneCount:     fallbackUsed,
            UnroutableSceneNumbers: unroutable.OrderBy(n => n).ToArray(),
            IsFullyRoutable:        unroutable.Count == 0 && (assignments.Count > 0));
    }

    // ─── Helpers ─────────────────────────────────────────────────────────

    private static RenderEngineCapability? PickEngineForMode(
        RenderMode mode,
        IReadOnlyList<RenderEngineCapability> capabilities,
        IReadOnlyDictionary<string, int> workingCounts)
    {
        // Highest Preference wins; ties broken by EngineId (Ordinal) for
        // deterministic output. Skip unhealthy + over-budget candidates.
        RenderEngineCapability? best = null;
        foreach (var c in capabilities)
        {
            if (!c.IsHealthy) continue;
            if (!c.SupportedModes.Contains(mode)) continue;
            var running = workingCounts.TryGetValue(c.EngineId, out var rc) ? rc : c.RunningJobCount;
            if (running >= c.MaxConcurrentJobs) continue;

            if (best is null) { best = c; continue; }
            if (c.Preference > best.Preference) { best = c; continue; }
            if (c.Preference == best.Preference
                && string.CompareOrdinal(c.EngineId, best.EngineId) < 0) best = c;
        }
        return best;
    }
}
