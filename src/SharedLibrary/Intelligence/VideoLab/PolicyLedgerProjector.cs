// ============================================================================
// PolicyLedgerProjector — Innovation 5.9a
// ============================================================================
// TWENTY-THIRD FUSION. The TIME axis. The first lab primitive that reasons
// over a SEQUENCE of PolicyMutationApplyReport rows rather than a single
// snapshot. Folds N reports into per-knob value traces so downstream
// primitives (5.9b oscillation, 5.9c forecast, 5.9d rollback) can reason
// over policy history.
//
// Pure: no clock, no I/O, no DI. Stateless. Deterministic. The "store" is
// the caller's IReadOnlyList — we project it.
//
// Discipline: §I-2 pure projection · §I-3 math visible · §K rule #5 additive.
// ============================================================================

using System;
using System.Collections.Generic;

namespace SharedLibrary.Intelligence.VideoLab;

/// <summary>One step in a knob's history: the value after the i-th apply.</summary>
public sealed record PolicyKnobHistoryStep(int Index, double Value);

/// <summary>Per-knob trace across the entire ledger.</summary>
public sealed record PolicyKnobTrace(
    string Knob,
    IReadOnlyList<PolicyKnobHistoryStep> Steps,
    double FirstValue,
    double LastValue,
    double Min,
    double Max,
    double NetDelta);   // Last - First

/// <summary>Full ledger projection.</summary>
public sealed record PolicyLedgerReport(
    IReadOnlyList<PolicyKnobTrace> KnobTraces,
    int SnapshotCount,
    string Reason);

public static class PolicyLedgerProjector
{
    private const string Ns = "VL.cog.time";

    private static readonly string[] Knobs =
    {
        "BudgetMs", "PadCoefficient", "MaxPadMultiplier", "NoStatsFallbackMultiplier",
        "DiscountPerSharedIngredient", "MaxClusterDiscount", "MinClusterSize",
        "MaxClusterSize", "JaccardThreshold",
    };

    /// <summary>Project a sequence of apply reports into per-knob traces.</summary>
    /// <remarks>
    /// Each report's MutatedPolicy is the value at index i+1; the BasePolicy of
    /// the first report is index 0. If the ledger is empty the result has
    /// SnapshotCount=0 and empty Steps for every knob.
    /// </remarks>
    public static PolicyLedgerReport Project(IReadOnlyList<PolicyMutationApplyReport> ledger)
    {
        if (ledger is null) throw new ArgumentNullException(nameof(ledger));

        var traces = new List<PolicyKnobTrace>(capacity: Knobs.Length);

        if (ledger.Count == 0)
        {
            foreach (var k in Knobs)
            {
                traces.Add(new PolicyKnobTrace(
                    Knob: k, Steps: Array.Empty<PolicyKnobHistoryStep>(),
                    FirstValue: 0, LastValue: 0, Min: 0, Max: 0, NetDelta: 0));
            }
            return new PolicyLedgerReport(traces, 0, $"{Ns} empty-ledger");
        }

        // Build the snapshot list: BasePolicy of the first row, then every MutatedPolicy.
        var snapshots = new List<ClusterAwareBudgetPolicy>(capacity: ledger.Count + 1)
        {
            ledger[0].BasePolicy,
        };
        for (int i = 0; i < ledger.Count; i++)
        {
            snapshots.Add(ledger[i].MutatedPolicy);
        }

        foreach (var knob in Knobs)
        {
            var steps = new List<PolicyKnobHistoryStep>(capacity: snapshots.Count);
            double min = double.PositiveInfinity, max = double.NegativeInfinity;
            for (int i = 0; i < snapshots.Count; i++)
            {
                var v = ReadKnob(snapshots[i], knob);
                steps.Add(new PolicyKnobHistoryStep(i, v));
                if (v < min) min = v;
                if (v > max) max = v;
            }
            var first = steps[0].Value;
            var last  = steps[steps.Count - 1].Value;
            traces.Add(new PolicyKnobTrace(
                Knob: knob, Steps: steps,
                FirstValue: first, LastValue: last,
                Min: min, Max: max, NetDelta: last - first));
        }

        return new PolicyLedgerReport(
            KnobTraces:    traces,
            SnapshotCount: snapshots.Count,
            Reason:        $"{Ns} snapshots={snapshots.Count} knobs={Knobs.Length}");
    }

    internal static double ReadKnob(ClusterAwareBudgetPolicy p, string knob) => knob switch
    {
        "BudgetMs"                    => p.BudgetMs,
        "PadCoefficient"              => p.PadCoefficient,
        "MaxPadMultiplier"            => p.MaxPadMultiplier,
        "NoStatsFallbackMultiplier"   => p.NoStatsFallbackMultiplier,
        "DiscountPerSharedIngredient" => p.DiscountPerSharedIngredient,
        "MaxClusterDiscount"          => p.MaxClusterDiscount,
        "MinClusterSize"              => p.MinClusterSize,
        "MaxClusterSize"              => p.MaxClusterSize,
        "JaccardThreshold"            => p.JaccardThreshold,
        _ => throw new ArgumentOutOfRangeException(nameof(knob), knob, "unknown knob"),
    };

    internal static IReadOnlyList<string> KnobNames => Knobs;
}
