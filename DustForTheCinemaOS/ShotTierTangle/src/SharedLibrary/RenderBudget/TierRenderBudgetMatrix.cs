// P2.1 — Signed pin of the per-story render-duration contract for the
// Bharat Five-Tier cinema pipeline. Pure-static, sealed, deterministic.
// Reason-trace Ns: cinema.phase2.render-budget.
//
// AUDIT (2026-05-14, audit-before-draft Rule 13):
//   • Existing `SharedLibrary.Intelligence.VideoLab.RenderBudgetPlanner`
//     (Innovation 5.2) is a SCHEDULER-LEVEL 0/1-knapsack across queued
//     jobs — a different surface; not the per-output duration contract.
//   • The five-tier test suite hard-codes (TargetDurationSec, tolerance)
//     pairs per story inline (T01..T09 found in
//     `tests/IntegrationTests/FiveTier/T0*_*_Test.cs`). No single
//     source of truth; drift between tests + production muxer is the
//     root cause of the baseline-44 `T02 reel renders end-to-end on
//     the laptop` failure (90s actual vs 30s±2s expected).
//   • T10..T13 do NOT exist as tests today — script-gen + storyboard
//     surfaces ship at P2.2 + P2.3. P2.1 pins the 9 known stories
//     + reserves the 4-slot extension explicitly.
//   • No `TierRenderBudget*` surface in `SharedLibrary/`. Greenfield.
//
// HONEST DEFERRAL (Vow-12):
//   This primitive pins the CONTRACT. It does NOT fix the muxer / TTS
//   trim path — that lands at P2.4 (Telugu voice-track stitcher) and
//   P2.7 (real Blender render dispatch). The T02 baseline-44 failure
//   therefore remains baseline-tolerated through P2.1; it flips green
//   at P2.4 / P2.7. The sub-plan's earlier "baseline-44 → 43" promise
//   for P2.1 was incorrect — corrected in the runbook §5.

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace SharedLibrary.RenderBudget;

/// <summary>P2.1 — one per-story render-duration row.</summary>
public sealed record TierRenderBudgetRow(
    string StoryId,
    string Tier,
    double TargetDurationSec,
    double ToleranceSec);

/// <summary>
/// P2.1 — Pure-static pin of the per-story render-duration contract.
/// Sealed so drift between the five-tier xUnit suite + production
/// muxer trips the P2.1 lint.
/// </summary>
public static class TierRenderBudgetMatrix
{
    public const string Ns = "cinema.phase2.render-budget";

    // ───── Canonical tier names ─────
    public const string TierA = "A";
    public const string TierB = "B";
    public const string TierC = "C";

    /// <summary>
    /// Per-story duration contract sorted Ordinal by StoryId.
    /// 9 rows pinned at P2.1; T10..T13 deferred to P2.2 script-gen.
    /// </summary>
    public static readonly ImmutableArray<TierRenderBudgetRow> Rows =
        ImmutableArray.Create(
            new TierRenderBudgetRow("T01", TierA, 30.0, 2.0),
            new TierRenderBudgetRow("T02", TierA, 30.0, 2.0),
            new TierRenderBudgetRow("T03", TierA, 30.0, 2.0),
            new TierRenderBudgetRow("T04", TierB, 60.0, 3.0),
            new TierRenderBudgetRow("T05", TierB, 90.0, 4.0),
            new TierRenderBudgetRow("T06", TierB, 60.0, 3.0),
            new TierRenderBudgetRow("T07", TierC, 30.0, 4.0),
            new TierRenderBudgetRow("T08", TierC, 30.0, 4.0),
            new TierRenderBudgetRow("T09", TierC, 30.0, 4.0)
        );

    /// <summary>Stories deferred to P2.2 script-gen — pinned for lint awareness.</summary>
    public static readonly ImmutableArray<string> DeferredStoryIds =
        ImmutableArray.Create("T10", "T11", "T12", "T13");

    /// <summary>Lookup by StoryId. Throws <see cref="KeyNotFoundException"/>.</summary>
    public static TierRenderBudgetRow For(string storyId)
    {
        ArgumentNullException.ThrowIfNull(storyId);
        foreach (var r in Rows)
            if (string.Equals(r.StoryId, storyId, StringComparison.Ordinal)) return r;
        throw new KeyNotFoundException(Ns + "|story-unknown|" + storyId);
    }

    /// <summary>True when <paramref name="actualSec"/> falls inside the row's tolerance band.</summary>
    public static bool Honours(TierRenderBudgetRow row, double actualSec)
    {
        ArgumentNullException.ThrowIfNull(row);
        return Math.Abs(actualSec - row.TargetDurationSec) <= row.ToleranceSec;
    }

    /// <summary>Canonical StoryIds sorted Ordinal.</summary>
    public static readonly ImmutableArray<string> CanonicalStoryIds =
        Rows.Select(r => r.StoryId)
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToImmutableArray();

    /// <summary>Canonical Tier names sorted Ordinal.</summary>
    public static readonly ImmutableArray<string> CanonicalTiers =
        Rows.Select(r => r.Tier)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(t => t, StringComparer.Ordinal)
            .ToImmutableArray();
}
