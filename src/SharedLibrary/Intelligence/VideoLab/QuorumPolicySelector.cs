// ============================================================================
// QuorumPolicySelector — Innovation 5.9f
// ============================================================================
// TWENTY-EIGHTH FUSION. The QUORUM axis. Given a list of (nodeId, policy)
// pairs from N lab nodes, builds a SINGLE consensus ClusterAwareBudgetPolicy
// by taking the per-knob MEDIAN. Median is robust to outliers (a single
// rogue node cannot pull the consensus). With odd N the median is the
// middle value; with even N we take the lower-middle to keep the result
// deterministic and conservative.
//
// Pure: no clock, no I/O. Deterministic. Stateless.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record NodePolicy(string NodeId, ClusterAwareBudgetPolicy Policy);

public sealed record QuorumPolicyReport(
    ClusterAwareBudgetPolicy ConsensusPolicy,
    int NodeCount,
    int UnanimousKnobCount,    // knobs where ALL nodes agree
    string Reason);

public static class QuorumPolicySelector
{
    private const string Ns = "VL.cog.quorum";

    public static QuorumPolicyReport Select(IReadOnlyList<NodePolicy> nodes)
    {
        if (nodes is null) throw new ArgumentNullException(nameof(nodes));
        if (nodes.Count == 0) throw new ArgumentException("at least one node required", nameof(nodes));
        foreach (var n in nodes)
            if (n is null || n.Policy is null)
                throw new ArgumentNullException(nameof(nodes), "node or policy cannot be null");

        long  budget   = LongMedian(nodes.Select(n => n.Policy.BudgetMs).ToArray());
        double pad     = DoubleMedian(nodes.Select(n => n.Policy.PadCoefficient).ToArray());
        double maxPad  = DoubleMedian(nodes.Select(n => n.Policy.MaxPadMultiplier).ToArray());
        double noStats = DoubleMedian(nodes.Select(n => n.Policy.NoStatsFallbackMultiplier).ToArray());
        double disc    = DoubleMedian(nodes.Select(n => n.Policy.DiscountPerSharedIngredient).ToArray());
        double maxDisc = DoubleMedian(nodes.Select(n => n.Policy.MaxClusterDiscount).ToArray());
        int   minSize  = IntMedian(nodes.Select(n => n.Policy.MinClusterSize).ToArray());
        int   maxSize  = IntMedian(nodes.Select(n => n.Policy.MaxClusterSize).ToArray());
        double jaccard = DoubleMedian(nodes.Select(n => n.Policy.JaccardThreshold).ToArray());

        var consensus = new ClusterAwareBudgetPolicy(
            BudgetMs:                    budget,
            PadCoefficient:              pad,
            MaxPadMultiplier:            maxPad,
            NoStatsFallbackMultiplier:   noStats,
            DiscountPerSharedIngredient: disc,
            MaxClusterDiscount:          maxDisc,
            MinClusterSize:              minSize,
            MaxClusterSize:              maxSize,
            JaccardThreshold:            jaccard);

        int unanimous = CountUnanimousKnobs(nodes);

        return new QuorumPolicyReport(
            ConsensusPolicy:    consensus,
            NodeCount:          nodes.Count,
            UnanimousKnobCount: unanimous,
            Reason:             $"{Ns} nodes={nodes.Count} unanimous={unanimous}/9");
    }

    // Lower-middle median: deterministic for even N.
    private static long LongMedian(long[] xs)
    {
        Array.Sort(xs);
        return xs[(xs.Length - 1) / 2];
    }

    private static int IntMedian(int[] xs)
    {
        Array.Sort(xs);
        return xs[(xs.Length - 1) / 2];
    }

    private static double DoubleMedian(double[] xs)
    {
        Array.Sort(xs);
        return xs[(xs.Length - 1) / 2];
    }

    private static int CountUnanimousKnobs(IReadOnlyList<NodePolicy> nodes)
    {
        int u = 0;
        if (nodes.All(n => n.Policy.BudgetMs                    == nodes[0].Policy.BudgetMs))                    u++;
        if (nodes.All(n => n.Policy.PadCoefficient              == nodes[0].Policy.PadCoefficient))              u++;
        if (nodes.All(n => n.Policy.MaxPadMultiplier            == nodes[0].Policy.MaxPadMultiplier))            u++;
        if (nodes.All(n => n.Policy.NoStatsFallbackMultiplier   == nodes[0].Policy.NoStatsFallbackMultiplier))   u++;
        if (nodes.All(n => n.Policy.DiscountPerSharedIngredient == nodes[0].Policy.DiscountPerSharedIngredient)) u++;
        if (nodes.All(n => n.Policy.MaxClusterDiscount          == nodes[0].Policy.MaxClusterDiscount))          u++;
        if (nodes.All(n => n.Policy.MinClusterSize              == nodes[0].Policy.MinClusterSize))              u++;
        if (nodes.All(n => n.Policy.MaxClusterSize              == nodes[0].Policy.MaxClusterSize))              u++;
        if (nodes.All(n => n.Policy.JaccardThreshold            == nodes[0].Policy.JaccardThreshold))            u++;
        return u;
    }
}
