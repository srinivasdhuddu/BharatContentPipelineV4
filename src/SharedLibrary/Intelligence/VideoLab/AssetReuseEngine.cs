// VL.cog.reuse — Asset Reuse Decision Engine.
//
// Closes the gap called out in the architecture review:
//   "Problem 5 — Asset intelligence lacks scoring … real system needs
//    similarity scoring + suitability scoring."
//   "Fallback Strategy: regenerate → retry → fallback asset."
//
// The chain so far reasons about RenderIR segments AFTER assets have been
// chosen. This file makes the per-asset reuse-vs-regenerate decision BEFORE
// an asset enters the IR — enforcing a strict two-threshold rule and a
// graceful-degrade cascade. Pure: no I/O, no ML.NET call-out, no GPT prompt.
// The scores are SUPPLIED by the caller (AssetIntelligenceService runs the
// ML.NET similarity + GPT suitability passes upstream); this engine just
// applies the policy.
//
// Plugs into the larger chain because:
//   - A REGENERATE decision produces a new asset whose ContentHash will
//     differ from the previous → caller files an EditChangeKind.InputContent
//     change against the existing IrSegmentSet → EditBlastRadiusAnalyzer
//     produces the predicted dirty-segment set BEFORE the regenerated asset
//     is even rendered. The two cognitive surfaces compose without coupling.
//
// Locked thresholds (architecture review verbatim):
//     reuse iff (Similarity ≥ 0.92  AND  Suitability ≥ 0.85)
// Defaults are constants here so callers can override per-job (e.g. relax
// thresholds for low-stakes drafts, tighten for hero scenes).
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public enum AssetReuseDecision
{
    /// <summary>The candidate cleared BOTH strict thresholds (≥0.92 sim ∧ ≥0.85 suit) — use as-is, zero generation cost.</summary>
    Reuse = 1,
    /// <summary>The candidate cleared the SOFT thresholds (≥0.80 / ≥0.80) but not strict — accept with operator-side micro-adjustment (review §"SoftReuseThreshold").</summary>
    SoftReuse = 2,
    /// <summary>No primary cleared even soft; a library-tier fallback asset was found.</summary>
    FallbackToLibrary = 3,
    /// <summary>No candidate and no fallback — must generate a new asset (still within retry budget).</summary>
    Regenerate = 4,
    /// <summary>Retry budget exhausted. Hard-gate the job: rendering MUST NOT start.</summary>
    Block = 5,
}

/// <summary>One candidate asset under consideration for a slot.</summary>
public sealed record AssetCandidate(
    string AssetId,
    /// <summary>0..1 ML.NET embedding cosine similarity vs the slot's brief.</summary>
    double SimilarityScore,
    /// <summary>0..1 GPT-graded fit to the slot's narrative role / style profile.</summary>
    double SuitabilityScore,
    /// <summary>True iff this candidate comes from the global /assets library (fallback tier).</summary>
    bool IsLibraryFallback);

/// <summary>The requirement specification for one asset slot in the script.</summary>
public sealed record AssetRequirement(
    string SlotId,
    string Kind,                          // "character" | "background" | "prop" | "audio"
    double MinSimilarity = AssetReuseEngine.DefaultMinSimilarity,
    double MinSuitability = AssetReuseEngine.DefaultMinSuitability,
    /// <summary>Soft-tier similarity floor (review §"SoftReuseThreshold = 0.80"). Must be ≤ <see cref="MinSimilarity"/>.</summary>
    double MinSoftSimilarity = AssetReuseEngine.DefaultMinSoftSimilarity,
    /// <summary>Soft-tier suitability floor (review §"SoftReuseThreshold = 0.80"). Must be ≤ <see cref="MinSuitability"/>.</summary>
    double MinSoftSuitability = AssetReuseEngine.DefaultMinSoftSuitability,
    /// <summary>How many regenerations attempted so far. Caller increments per attempt.</summary>
    int RegenerationAttempts = 0,
    /// <summary>Hard cap on regenerations — once exceeded, the slot blocks the job.</summary>
    int MaxRegenerationAttempts = 3);

/// <summary>The verdict for one slot.</summary>
public sealed record AssetReuseVerdict(
    AssetRequirement Requirement,
    AssetReuseDecision Decision,
    /// <summary>The chosen candidate when Decision=Reuse or FallbackToLibrary; null otherwise.</summary>
    AssetCandidate? Chosen,
    /// <summary>Combined score (Similarity × 0.5 + Suitability × 0.5) for the chosen candidate; 0 when none.</summary>
    double ChosenCombinedScore,
    /// <summary>Reason string surfaced to operators / logs. Always populated.</summary>
    string Reason);

/// <summary>The job-level rollup across many slot verdicts. Drives the hard gate.</summary>
public sealed record JobAssetReadiness(
    int TotalSlotCount,
    int ReuseCount,
    int SoftReuseCount,
    int FallbackCount,
    int RegenerateCount,
    int BlockedCount,
    /// <summary>Goldilocks invariant: the renderer may start iff every slot is Reuse, SoftReuse, or FallbackToLibrary.</summary>
    bool IsReadyToRender,
    IReadOnlyList<AssetReuseVerdict> Verdicts);

public static class AssetReuseEngine
{
    /// <summary>Architecture review §"SMART CHECK": strict reuse iff Similarity ≥ 0.92.</summary>
    public const double DefaultMinSimilarity = 0.92;
    /// <summary>Architecture review §"SMART CHECK": strict reuse iff Suitability ≥ 0.85.</summary>
    public const double DefaultMinSuitability = 0.85;
    /// <summary>Architecture review §"SoftReuseThreshold = 0.80" — soft tier similarity floor.</summary>
    public const double DefaultMinSoftSimilarity = 0.80;
    /// <summary>Architecture review §"SoftReuseThreshold = 0.80" — soft tier suitability floor.</summary>
    public const double DefaultMinSoftSuitability = 0.80;
    /// <summary>Architecture review §"Library Drift Bias": penalty subtracted from a library candidate's combined score
    /// to discourage drift toward generic curated content over time. Caller-visible via <see cref="AssetReuseVerdict.ChosenCombinedScore"/>.</summary>
    public const double LibraryDriftPenalty = 0.05;

    /// <summary>
    /// Decide for ONE slot. Pure: no I/O. The supplied <paramref name="candidates"/>
    /// are already ranked-or-unranked — this method picks the highest combined-score
    /// candidate that clears both thresholds, falls back to a library-tier candidate
    /// if any exists, else triggers regenerate (or block, if retry budget exhausted).
    /// </summary>
    public static AssetReuseVerdict Decide(
        AssetRequirement requirement,
        IReadOnlyList<AssetCandidate> candidates)
    {
        if (requirement is null) throw new System.ArgumentNullException(nameof(requirement));
        if (candidates  is null) throw new System.ArgumentNullException(nameof(candidates));

        // Pass 1 — best candidate that clears BOTH thresholds. NOT a library fallback.
        AssetCandidate? bestPrimary = null;
        double bestPrimaryScore = double.NegativeInfinity;
        foreach (var c in candidates)
        {
            if (c.IsLibraryFallback) continue;
            if (c.SimilarityScore  < requirement.MinSimilarity)  continue;
            if (c.SuitabilityScore < requirement.MinSuitability) continue;

            var score = Combined(c);
            if (score > bestPrimaryScore) { bestPrimaryScore = score; bestPrimary = c; }
        }
        if (bestPrimary is not null)
        {
            return new AssetReuseVerdict(
                requirement, AssetReuseDecision.Reuse, bestPrimary, bestPrimaryScore,
                Reason: $"reuse: similarity={bestPrimary.SimilarityScore:F3} ≥ {requirement.MinSimilarity:F2}, "
                      + $"suitability={bestPrimary.SuitabilityScore:F3} ≥ {requirement.MinSuitability:F2}");
        }

        // Pass 2 — SOFT-tier primary. The architecture review §"SoftReuseThreshold"
        // observed that the strict 0.92/0.85 bar over-rejects in practice
        // (e.g. 0.91/0.95 gets regenerated despite being a perfectly good asset).
        // SoftReuse accepts candidates that clear a relaxed bar (default 0.80/0.80)
        // with the operator-side understanding that they may need micro-adjustment
        // before final composite. Cost-wise: SoftReuse << Regenerate.
        AssetCandidate? bestSoft = null;
        double bestSoftScore = double.NegativeInfinity;
        foreach (var c in candidates)
        {
            if (c.IsLibraryFallback) continue;
            if (c.SimilarityScore  < requirement.MinSoftSimilarity)  continue;
            if (c.SuitabilityScore < requirement.MinSoftSuitability) continue;
            // Already excluded from strict by the previous pass — anything that
            // passes BOTH strict thresholds was caught above. Anything reaching
            // here that ALSO clears strict was already returned; safe to evaluate.

            var score = Combined(c);
            if (score > bestSoftScore) { bestSoftScore = score; bestSoft = c; }
        }
        if (bestSoft is not null)
        {
            return new AssetReuseVerdict(
                requirement, AssetReuseDecision.SoftReuse, bestSoft, bestSoftScore,
                Reason: $"soft-reuse: similarity={bestSoft.SimilarityScore:F3} ≥ {requirement.MinSoftSimilarity:F2}, "
                      + $"suitability={bestSoft.SuitabilityScore:F3} ≥ {requirement.MinSoftSuitability:F2} "
                      + $"(below strict {requirement.MinSimilarity:F2}/{requirement.MinSuitability:F2} — micro-adjust recommended)");
        }

        // Pass 3 — library-tier fallback. Library candidates clear a RELAXED bar:
        // they only need to pass similarity (suitability is by curation). This
        // matches the architecture-review fallback-cascade intent: a curated
        // library asset is always a graceful degrade vs. a hard block.
        AssetCandidate? bestFallback = null;
        double bestFallbackScore = double.NegativeInfinity;
        foreach (var c in candidates)
        {
            if (!c.IsLibraryFallback) continue;
            if (c.SimilarityScore < requirement.MinSimilarity) continue;
            var score = Combined(c);
            if (score > bestFallbackScore) { bestFallbackScore = score; bestFallback = c; }
        }
        if (bestFallback is not null)
        {
            return new AssetReuseVerdict(
                requirement, AssetReuseDecision.FallbackToLibrary, bestFallback, bestFallbackScore,
                Reason: $"fallback-to-library: no primary cleared thresholds, "
                      + $"library asset '{bestFallback.AssetId}' similarity={bestFallback.SimilarityScore:F3}");
        }

        // Pass 4 — retry-budget arithmetic. Regenerate or hard-block.
        if (requirement.RegenerationAttempts < requirement.MaxRegenerationAttempts)
        {
            return new AssetReuseVerdict(
                requirement, AssetReuseDecision.Regenerate, Chosen: null, ChosenCombinedScore: 0,
                Reason: $"regenerate: attempt {requirement.RegenerationAttempts + 1}/{requirement.MaxRegenerationAttempts} "
                      + $"(no candidate cleared soft thresholds {requirement.MinSoftSimilarity:F2}/{requirement.MinSoftSuitability:F2}, "
                      + $"no library fallback at similarity≥{requirement.MinSimilarity:F2})");
        }

        return new AssetReuseVerdict(
            requirement, AssetReuseDecision.Block, Chosen: null, ChosenCombinedScore: 0,
            Reason: $"block: regeneration budget exhausted ({requirement.RegenerationAttempts}/{requirement.MaxRegenerationAttempts})");
    }

    /// <summary>
    /// Roll up many per-slot verdicts into a job-level readiness gate.
    /// <see cref="JobAssetReadiness.IsReadyToRender"/> is the hard gate the
    /// architecture review insisted on: rendering MUST NOT start until every
    /// slot is Reuse, SoftReuse, or FallbackToLibrary. Even one Regenerate /
    /// Block slot blocks the gate.
    /// </summary>
    public static JobAssetReadiness Rollup(IReadOnlyList<AssetReuseVerdict> verdicts)
    {
        if (verdicts is null) throw new System.ArgumentNullException(nameof(verdicts));

        int reuse = 0, soft = 0, fallback = 0, regen = 0, blocked = 0;
        foreach (var v in verdicts)
        {
            switch (v.Decision)
            {
                case AssetReuseDecision.Reuse:             reuse++;    break;
                case AssetReuseDecision.SoftReuse:         soft++;     break;
                case AssetReuseDecision.FallbackToLibrary: fallback++; break;
                case AssetReuseDecision.Regenerate:        regen++;    break;
                case AssetReuseDecision.Block:             blocked++;  break;
            }
        }

        // Hard gate: every slot must be in a "have-an-asset" state.
        bool ready = (regen == 0) && (blocked == 0) && (verdicts.Count > 0);

        return new JobAssetReadiness(
            TotalSlotCount:   verdicts.Count,
            ReuseCount:       reuse,
            SoftReuseCount:   soft,
            FallbackCount:    fallback,
            RegenerateCount:  regen,
            BlockedCount:     blocked,
            IsReadyToRender:  ready,
            Verdicts:         verdicts.ToArray());
    }

    // Equal-weight blend with a small penalty for library-tier candidates so
    // that within tie-breaks (and in downstream cost analysis like ETA Engine)
    // primary candidates are slightly preferred. Architecture review §"Library
    // Drift Bias": -0.05 prevents the system from monotonically drifting toward
    // generic curated content as the library grows.
    private static double Combined(AssetCandidate c)
    {
        var raw = (c.SimilarityScore * 0.5) + (c.SuitabilityScore * 0.5);
        return c.IsLibraryFallback ? raw - LibraryDriftPenalty : raw;
    }
}
