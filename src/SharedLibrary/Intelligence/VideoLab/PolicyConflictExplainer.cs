// ============================================================================
// PolicyConflictExplainer — Innovation 5.9g
// ============================================================================
// TWENTY-NINTH FUSION. The EXPLAIN axis (distributed flavour). For each of
// the 9 knobs, surfaces (Min, Max, Range, DistinctCount, NodesAtMin,
// NodesAtMax). Operator UI shows: "MaxClusterDiscount: 4 distinct values
// across 7 nodes; nodes A,B at 0.20; nodes E,F at 0.45."
//
// Pure: no clock, no I/O. Deterministic. Stateless.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record PolicyKnobConflict(
    string Knob,
    double Min,
    double Max,
    double Range,
    int DistinctValueCount,
    IReadOnlyList<string> NodesAtMin,
    IReadOnlyList<string> NodesAtMax,
    bool HasConflict);

public sealed record PolicyConflictReport(
    IReadOnlyList<PolicyKnobConflict> KnobConflicts,
    int ConflictingKnobCount,
    int NodeCount,
    string Reason);

public static class PolicyConflictExplainer
{
    private const string Ns = "VL.cog.conflict";

    public static PolicyConflictReport Explain(IReadOnlyList<NodePolicy> nodes)
    {
        if (nodes is null) throw new ArgumentNullException(nameof(nodes));
        if (nodes.Count == 0) throw new ArgumentException("at least one node required", nameof(nodes));
        foreach (var n in nodes)
            if (n is null || n.Policy is null)
                throw new ArgumentNullException(nameof(nodes), "node or policy cannot be null");

        var rows = new List<PolicyKnobConflict>(9)
        {
            BuildRow("BudgetMs",                    nodes, n => n.Policy.BudgetMs),
            BuildRow("PadCoefficient",              nodes, n => n.Policy.PadCoefficient),
            BuildRow("MaxPadMultiplier",            nodes, n => n.Policy.MaxPadMultiplier),
            BuildRow("NoStatsFallbackMultiplier",   nodes, n => n.Policy.NoStatsFallbackMultiplier),
            BuildRow("DiscountPerSharedIngredient", nodes, n => n.Policy.DiscountPerSharedIngredient),
            BuildRow("MaxClusterDiscount",          nodes, n => n.Policy.MaxClusterDiscount),
            BuildRow("MinClusterSize",              nodes, n => n.Policy.MinClusterSize),
            BuildRow("MaxClusterSize",              nodes, n => n.Policy.MaxClusterSize),
            BuildRow("JaccardThreshold",            nodes, n => n.Policy.JaccardThreshold),
        };

        int conflicting = rows.Count(r => r.HasConflict);

        return new PolicyConflictReport(
            KnobConflicts:        rows,
            ConflictingKnobCount: conflicting,
            NodeCount:            nodes.Count,
            Reason:               $"{Ns} conflicting={conflicting}/9 nodes={nodes.Count}");
    }

    private static PolicyKnobConflict BuildRow(
        string knob,
        IReadOnlyList<NodePolicy> nodes,
        Func<NodePolicy, double> read)
    {
        var values = new double[nodes.Count];
        for (int i = 0; i < nodes.Count; i++) values[i] = read(nodes[i]);

        double min = values[0], max = values[0];
        for (int i = 1; i < values.Length; i++)
        {
            if (values[i] < min) min = values[i];
            if (values[i] > max) max = values[i];
        }

        var distinct = new HashSet<double>(values).Count;

        var nodesAtMin = new List<string>();
        var nodesAtMax = new List<string>();
        for (int i = 0; i < nodes.Count; i++)
        {
            if (values[i] == min) nodesAtMin.Add(nodes[i].NodeId);
            if (values[i] == max && values[i] != min) nodesAtMax.Add(nodes[i].NodeId);
        }

        return new PolicyKnobConflict(
            Knob:               knob,
            Min:                min,
            Max:                max,
            Range:              max - min,
            DistinctValueCount: distinct,
            NodesAtMin:         nodesAtMin,
            NodesAtMax:         nodesAtMax,
            HasConflict:        distinct > 1);
    }
}
