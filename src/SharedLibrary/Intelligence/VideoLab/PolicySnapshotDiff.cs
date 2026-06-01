// ============================================================================
// PolicySnapshotDiff — Innovation 5.8i
// ============================================================================
// NINETEENTH FUSION. The DIFF axis. Pure structural comparison of two
// ClusterAwareBudgetPolicy records, surfaced as a flat list of changed-knob
// rows. Operator audit-log UI consumes this directly: "what changed in the
// policy between yesterday and today?"
//
// Pure: no clock, no I/O, no recomputation. Just reflection-free explicit
// per-knob comparison so the math is fully visible.
// ============================================================================

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record PolicyKnobDelta(
    string Knob,
    double BeforeValue,
    double AfterValue,
    double AbsoluteDelta,
    double RelativeDelta,   // (after-before)/before; 0 when before=0
    bool Changed);

public sealed record PolicySnapshotDiffReport(
    IReadOnlyList<PolicyKnobDelta> KnobDeltas,
    int ChangedKnobCount,
    int UnchangedKnobCount,
    string Reason);

public static class PolicySnapshotDiff
{
    private const string Ns = "VL.cog.diff";

    public static PolicySnapshotDiffReport Diff(
        ClusterAwareBudgetPolicy before, ClusterAwareBudgetPolicy after)
    {
        if (before is null) throw new ArgumentNullException(nameof(before));
        if (after is null) throw new ArgumentNullException(nameof(after));

        var rows = new List<PolicyKnobDelta>(capacity: 9)
        {
            Row("BudgetMs",                    before.BudgetMs,                    after.BudgetMs),
            Row("PadCoefficient",              before.PadCoefficient,              after.PadCoefficient),
            Row("MaxPadMultiplier",            before.MaxPadMultiplier,            after.MaxPadMultiplier),
            Row("NoStatsFallbackMultiplier",   before.NoStatsFallbackMultiplier,   after.NoStatsFallbackMultiplier),
            Row("DiscountPerSharedIngredient", before.DiscountPerSharedIngredient, after.DiscountPerSharedIngredient),
            Row("MaxClusterDiscount",          before.MaxClusterDiscount,          after.MaxClusterDiscount),
            Row("MinClusterSize",              before.MinClusterSize,              after.MinClusterSize),
            Row("MaxClusterSize",              before.MaxClusterSize,              after.MaxClusterSize),
            Row("JaccardThreshold",            before.JaccardThreshold,            after.JaccardThreshold),
        };

        int changed = 0, unchanged = 0;
        foreach (var r in rows) if (r.Changed) changed++; else unchanged++;

        return new PolicySnapshotDiffReport(
            KnobDeltas:         rows,
            ChangedKnobCount:   changed,
            UnchangedKnobCount: unchanged,
            Reason:             $"{Ns}: changed={changed} unchanged={unchanged}");
    }

    private static PolicyKnobDelta Row(string knob, double before, double after)
    {
        var delta = after - before;
        var rel = before == 0.0 ? 0.0 : delta / before;
        return new PolicyKnobDelta(
            Knob:          knob,
            BeforeValue:   before,
            AfterValue:    after,
            AbsoluteDelta: delta,
            RelativeDelta: rel,
            Changed:       before != after);
    }
}
