// VL.cog.lifecycle — Job Lifecycle Coordinator (the capstone).
//
// The architecture review's 9-stage sequence is, today, just a diagram.
// The cognitive surfaces (RenderModeProfile, AssetReadiness, BlastRadius,
// EtaCalculator) all exist but nothing enforces ORDERING — an Orchestrator
// could happily start render before assets are ready, or skip mode planning,
// and the cognitive surfaces would silently produce nonsense.
//
// This file is the gate. Pure deterministic state machine that:
//
//   1. Models the 9 stages as a strict ordered enum (no skipping forward,
//      no sliding backward — monotonic progression).
//   2. Each transition Stage[N] → Stage[N+1] is gated by the EXACT cognitive
//      surface output that proves Stage[N] actually completed:
//          1→2  : ScriptHash present                   (Stage 1 evidence)
//          2→3  : JobRenderModeProfile present         (VL.cog.mode output)
//          3→4  : AssetRequirements built              (Stage 3 evidence)
//          4→5  : JobAssetReadiness.IsReadyToRender    (VL.cog.reuse hard gate)
//          5→6  : HasRenderIR true                     (Stage 6 builder ran)
//          6→7  : RenderArtifactKey present            (Stage 7 dispatch ack)
//          7→8  : VideoLab outputs (concat + ETA)      (VL.2.concat + eta)
//          8→9  : ExportArtifactKey present            (Stage 9 publish ack)
//   3. Returns a TransitionResult that ALWAYS carries a human-readable
//      reason — operators see exactly why a job is stuck ("AssetsInFlight:
//      readiness has 2 Regenerate slots, 0 Blocked, 3 Reuse, 1 SoftReuse").
//   4. Detects Blocked + Failed terminal states distinctly from "still
//      working" — the Orchestrator's retry policy keys off this.
//
// Pure: no I/O, no clock reads, no allocation per call beyond the result
// record. Determinism: same (state, context) → identical TransitionResult,
// byte-for-byte (locked by test).
//
// What this is NOT:
//   - Not a workflow engine. Caller drives via repeated TryAdvance() calls.
//   - Not async. Caller wraps with whatever async boundary it needs.
//   - Not persistent. Caller persists JobLifecycleState if it wants to
//     resume across process restarts.
// These three "nots" are intentional — they keep the policy testable in
// pure-function tests without any orchestrator scaffolding.

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>The 9 stages of the architecture-review pipeline, in strict order.</summary>
public enum JobLifecycleStage
{
    /// <summary>Stage 0 — initial state before anything happens.</summary>
    Created            = 0,
    /// <summary>Stage 1 — script is locked + hashed; downstream caches keyed by this hash.</summary>
    ScriptLocked       = 1,
    /// <summary>Stage 2 — per-scene render-mode plan + job-level profile produced.</summary>
    RenderModePlanned  = 2,
    /// <summary>Stage 3 — mode-aware asset requirements built for every slot.</summary>
    AssetsPlanned      = 3,
    /// <summary>Stage 4 — asset pipeline running (regenerate / fetch / library lookups in flight).</summary>
    AssetsInFlight     = 4,
    /// <summary>Stage 5 — JobAssetReadiness.IsReadyToRender == true (hard gate cleared).</summary>
    AssetsReady        = 5,
    /// <summary>Stage 6 — RenderIR built; segments are hashable and ready for dispatch.</summary>
    RenderIRBuilt      = 6,
    /// <summary>Stage 7 — render engine running (full or incremental per BlastRadius).</summary>
    RenderInProgress   = 7,
    /// <summary>Stage 8 — Video Lab analysis complete (concat plan + ETA recorded).</summary>
    VideoLabComplete   = 8,
    /// <summary>Stage 9 — final asset published (terminal success).</summary>
    ExportReady        = 9,
}

/// <summary>Outcome category of one TryAdvance call.</summary>
public enum JobLifecycleOutcome
{
    /// <summary>Stage advanced to the next ordered stage.</summary>
    Advanced = 1,
    /// <summary>Gate not met yet, but transient — caller should retry after work upstream.</summary>
    Stayed = 2,
    /// <summary>Hard block — usually JobAssetReadiness.BlockedCount > 0. Operator must intervene.</summary>
    Blocked = 3,
    /// <summary>Terminal failure — non-recoverable.</summary>
    Failed = 4,
}

/// <summary>
/// Bundle of optional cognitive-surface evidence. Every field is nullable
/// because the coordinator is consulted at every stage and the caller fills
/// in fields as upstream work completes.
/// </summary>
/// <param name="ScriptHash">Stage 1 evidence: deterministic hash of the locked script.</param>
/// <param name="ModeProfile">Stage 2 evidence: <see cref="JobRenderModeProfile"/> from VL.cog.mode.</param>
/// <param name="AssetRequirementCount">Stage 3 evidence: number of slots in the asset plan (0 = not yet planned).</param>
/// <param name="Readiness">Stages 4/5 evidence: <see cref="JobAssetReadiness"/> from VL.cog.reuse.</param>
/// <param name="HasRenderIR">Stage 6 evidence: RenderIR builder produced an IR.</param>
/// <param name="RenderArtifactKey">Stage 7 evidence: render dispatch acked + artifact key returned.</param>
/// <param name="ConcatPlanReady">Stage 8 evidence: <see cref="SegmentConcatPlan"/> built (VL.2.concat).</param>
/// <param name="EtaEstimate">Stage 8 evidence: final <see cref="JobEtaEstimate"/> recorded for audit.</param>
/// <param name="ExportArtifactKey">Stage 9 evidence: published asset URL / object key.</param>
/// <param name="HasFailed">Caller-supplied terminal failure flag (e.g. 4xx from upstream service).</param>
/// <param name="FailureReason">Human-readable failure detail, surfaced verbatim in TransitionResult.</param>
public sealed record JobLifecycleContext(
    string? ScriptHash               = null,
    JobRenderModeProfile? ModeProfile = null,
    int AssetRequirementCount        = 0,
    JobAssetReadiness? Readiness     = null,
    bool HasRenderIR                 = false,
    string? RenderArtifactKey        = null,
    bool ConcatPlanReady             = false,
    JobEtaEstimate? EtaEstimate      = null,
    string? ExportArtifactKey        = null,
    bool HasFailed                   = false,
    string? FailureReason            = null);

/// <summary>One TryAdvance call's outcome.</summary>
/// <param name="From">Stage the coordinator was called against.</param>
/// <param name="To">Stage after the call (== From when Stayed/Blocked/Failed).</param>
/// <param name="Outcome">Category of result.</param>
/// <param name="Reason">Always populated; operator-facing one-liner.</param>
public sealed record JobLifecycleTransition(
    JobLifecycleStage From,
    JobLifecycleStage To,
    JobLifecycleOutcome Outcome,
    string Reason)
{
    public bool DidAdvance => Outcome == JobLifecycleOutcome.Advanced;
    public bool IsTerminal => Outcome == JobLifecycleOutcome.Failed
                           || (Outcome == JobLifecycleOutcome.Advanced && To == JobLifecycleStage.ExportReady);
}

public static class JobLifecycleCoordinator
{
    /// <summary>
    /// Try to advance the job from <paramref name="current"/> to the next
    /// stage given the cognitive evidence in <paramref name="context"/>.
    /// Pure: same inputs always produce the same result. Caller decides when
    /// to call again and what to do with the outcome.
    /// </summary>
    public static JobLifecycleTransition TryAdvance(JobLifecycleStage current, JobLifecycleContext context)
    {
        if (context is null) throw new ArgumentNullException(nameof(context));

        // Terminal failure short-circuits everything.
        if (context.HasFailed)
        {
            return new JobLifecycleTransition(current, current, JobLifecycleOutcome.Failed,
                Reason: $"failed: {context.FailureReason ?? "(no reason supplied)"}");
        }

        // Already at terminal success — idempotent.
        if (current == JobLifecycleStage.ExportReady)
        {
            return new JobLifecycleTransition(current, current, JobLifecycleOutcome.Stayed,
                Reason: "already at terminal stage ExportReady");
        }

        return current switch
        {
            JobLifecycleStage.Created           => GateScriptLocked(context),
            JobLifecycleStage.ScriptLocked      => GateRenderModePlanned(context),
            JobLifecycleStage.RenderModePlanned => GateAssetsPlanned(context),
            JobLifecycleStage.AssetsPlanned     => GateAssetsInFlight(context),
            JobLifecycleStage.AssetsInFlight    => GateAssetsReady(context),
            JobLifecycleStage.AssetsReady       => GateRenderIRBuilt(context),
            JobLifecycleStage.RenderIRBuilt     => GateRenderInProgress(context),
            JobLifecycleStage.RenderInProgress  => GateVideoLabComplete(context),
            JobLifecycleStage.VideoLabComplete  => GateExportReady(context),
            _ => new JobLifecycleTransition(current, current, JobLifecycleOutcome.Stayed,
                    Reason: $"unhandled stage {current}"),
        };
    }

    /// <summary>
    /// Drive the coordinator to a fixed point (no more advancement possible).
    /// Returns the trace of every transition for audit + operator UI replay.
    /// Stops on Blocked or Failed. Pure: no allocation beyond the trace list.
    /// </summary>
    public static IReadOnlyList<JobLifecycleTransition> AdvanceToFixedPoint(
        JobLifecycleStage current, JobLifecycleContext context)
    {
        if (context is null) throw new ArgumentNullException(nameof(context));

        var trace = new List<JobLifecycleTransition>();
        var state = current;

        // Bound the loop — we can advance at most 9 stages from Created.
        for (int i = 0; i <= 10; i++)
        {
            var t = TryAdvance(state, context);
            trace.Add(t);
            if (!t.DidAdvance) break;          // Stayed | Blocked | Failed
            if (t.To == state)  break;         // defensive: no progress
            state = t.To;
            if (state == JobLifecycleStage.ExportReady) break;
        }

        return trace;
    }

    // ─── Per-stage gates ─────────────────────────────────────────────────

    private static JobLifecycleTransition GateScriptLocked(JobLifecycleContext c)
    {
        if (string.IsNullOrWhiteSpace(c.ScriptHash))
        {
            return Stay(JobLifecycleStage.Created,
                "stage 1 gate: ScriptHash not set — Script lock has not run");
        }
        return Advance(JobLifecycleStage.Created, JobLifecycleStage.ScriptLocked,
            $"stage 1 → 2: script hash {Short(c.ScriptHash!)} accepted");
    }

    private static JobLifecycleTransition GateRenderModePlanned(JobLifecycleContext c)
    {
        if (c.ModeProfile is null || c.ModeProfile.TotalSceneCount == 0)
        {
            return Stay(JobLifecycleStage.ScriptLocked,
                "stage 2 gate: JobRenderModeProfile missing or empty — run RenderModePlanner");
        }
        return Advance(JobLifecycleStage.ScriptLocked, JobLifecycleStage.RenderModePlanned,
            $"stage 2 → 3: mode profile ready (dominant={c.ModeProfile.DominantMode}, " +
            $"scenes={c.ModeProfile.TotalSceneCount}, blender={c.ModeProfile.BlenderSceneCount})");
    }

    private static JobLifecycleTransition GateAssetsPlanned(JobLifecycleContext c)
    {
        if (c.AssetRequirementCount <= 0)
        {
            return Stay(JobLifecycleStage.RenderModePlanned,
                "stage 3 gate: AssetRequirementCount == 0 — AssetPlanner has not produced slots yet");
        }
        return Advance(JobLifecycleStage.RenderModePlanned, JobLifecycleStage.AssetsPlanned,
            $"stage 3 → 4: {c.AssetRequirementCount} asset slot(s) planned (mode-aware via factory)");
    }

    private static JobLifecycleTransition GateAssetsInFlight(JobLifecycleContext c)
    {
        // Stage 4 is "asset pipeline running" — we transition into it as soon
        // as the plan exists. The interesting gate is 4 → 5 (assets ready).
        // Once Readiness exists, we can move into AssetsInFlight regardless;
        // the next gate decides ready vs blocked.
        if (c.Readiness is null)
        {
            return Stay(JobLifecycleStage.AssetsPlanned,
                "stage 4 gate: Readiness rollup not yet available — AssetFactory has not reported");
        }
        return Advance(JobLifecycleStage.AssetsPlanned, JobLifecycleStage.AssetsInFlight,
            $"stage 4 → 5: asset pipeline reporting (reuse={c.Readiness.ReuseCount}, " +
            $"soft={c.Readiness.SoftReuseCount}, fallback={c.Readiness.FallbackCount}, " +
            $"regen={c.Readiness.RegenerateCount}, blocked={c.Readiness.BlockedCount})");
    }

    private static JobLifecycleTransition GateAssetsReady(JobLifecycleContext c)
    {
        // THE GATE. Architecture review's hard rule: render MUST NOT start
        // until every slot is Reuse, SoftReuse, or FallbackToLibrary.
        var r = c.Readiness;
        if (r is null)
        {
            return Stay(JobLifecycleStage.AssetsInFlight,
                "stage 5 gate: Readiness disappeared — caller error");
        }
        if (r.BlockedCount > 0)
        {
            return new JobLifecycleTransition(
                JobLifecycleStage.AssetsInFlight, JobLifecycleStage.AssetsInFlight,
                JobLifecycleOutcome.Blocked,
                $"stage 5 BLOCK: {r.BlockedCount} slot(s) over retry budget — operator intervention required");
        }
        if (!r.IsReadyToRender)
        {
            return Stay(JobLifecycleStage.AssetsInFlight,
                $"stage 5 gate: not ready (regen={r.RegenerateCount}, blocked={r.BlockedCount}) — " +
                "AssetFactory still working");
        }
        return Advance(JobLifecycleStage.AssetsInFlight, JobLifecycleStage.AssetsReady,
            $"stage 5 → 6: hard gate cleared — {r.TotalSlotCount} slot(s) all in Reuse/Soft/Fallback");
    }

    private static JobLifecycleTransition GateRenderIRBuilt(JobLifecycleContext c)
    {
        if (!c.HasRenderIR)
        {
            return Stay(JobLifecycleStage.AssetsReady,
                "stage 6 gate: RenderIR not built — Scene Composer has not run");
        }
        return Advance(JobLifecycleStage.AssetsReady, JobLifecycleStage.RenderIRBuilt,
            "stage 6 → 7: RenderIR built and ready for engine dispatch");
    }

    private static JobLifecycleTransition GateRenderInProgress(JobLifecycleContext c)
    {
        if (string.IsNullOrWhiteSpace(c.RenderArtifactKey))
        {
            return Stay(JobLifecycleStage.RenderIRBuilt,
                "stage 7 gate: RenderArtifactKey not set — render dispatch not acked");
        }
        return Advance(JobLifecycleStage.RenderIRBuilt, JobLifecycleStage.RenderInProgress,
            $"stage 7 → 8: render produced artifact {Short(c.RenderArtifactKey!)}");
    }

    private static JobLifecycleTransition GateVideoLabComplete(JobLifecycleContext c)
    {
        if (!c.ConcatPlanReady)
        {
            return Stay(JobLifecycleStage.RenderInProgress,
                "stage 8 gate: SegmentConcatPlan not built — VL.2.concat skipped");
        }
        if (c.EtaEstimate is null)
        {
            return Stay(JobLifecycleStage.RenderInProgress,
                "stage 8 gate: JobEtaEstimate not recorded — VL.cog.eta skipped");
        }
        return Advance(JobLifecycleStage.RenderInProgress, JobLifecycleStage.VideoLabComplete,
            $"stage 8 → 9: video-lab analysis complete (concat ready, ETA recorded p50={c.EtaEstimate.P50Ms:F0}ms)");
    }

    private static JobLifecycleTransition GateExportReady(JobLifecycleContext c)
    {
        if (string.IsNullOrWhiteSpace(c.ExportArtifactKey))
        {
            return Stay(JobLifecycleStage.VideoLabComplete,
                "stage 9 gate: ExportArtifactKey not set — final publish has not acked");
        }
        return Advance(JobLifecycleStage.VideoLabComplete, JobLifecycleStage.ExportReady,
            $"stage 9 → terminal: published as {Short(c.ExportArtifactKey!)}");
    }

    // ─── Helpers ─────────────────────────────────────────────────────────

    private static JobLifecycleTransition Advance(JobLifecycleStage from, JobLifecycleStage to, string reason) =>
        new(from, to, JobLifecycleOutcome.Advanced, reason);

    private static JobLifecycleTransition Stay(JobLifecycleStage at, string reason) =>
        new(at, at, JobLifecycleOutcome.Stayed, reason);

    private static string Short(string s) => s.Length <= 12 ? s : s.Substring(0, 8) + "…";
}
