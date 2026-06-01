using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class BeliefPropagationTests
{
    private static double[,] Eye(int k, double on, double off)
    {
        var m = new double[k, k];
        for (int i = 0; i < k; i++)
            for (int j = 0; j < k; j++)
                m[i, j] = i == j ? on : off;
        return m;
    }

    [Fact]
    public void Run_TwoNodeChain_AgreeingPotentials_ProducesAlignedMarginals()
    {
        // 2 nodes, K=2, strong agreement potential.
        var unary = new[] { new[] { 0.7, 0.3 }, new[] { 0.5, 0.5 } };
        var edges = new[] { new BeliefPropagation.Edge(0, 1, Eye(2, 9.0, 1.0)) };
        var r = BeliefPropagation.Run(2, 2, unary, edges);

        Assert.Equal(2, r.Marginals.Count);
        Assert.Equal(1.0, r.Marginals[0].Sum(), 8);
        Assert.Equal(1.0, r.Marginals[1].Sum(), 8);
        // Node 0 still favours state 0 (its prior is stronger anyway).
        Assert.True(r.Marginals[0][0] > r.Marginals[0][1]);
        // Node 1 pulled toward 0 by agreement potential despite uniform prior.
        Assert.True(r.Marginals[1][0] > r.Marginals[1][1]);
        Assert.Contains("VL.cog.bp", r.Reason);
    }

    [Fact]
    public void Run_StarGraph_RootMarginalCombinesAllLeafEvidence()
    {
        // Star: 0 center, 1,2,3 leaves. Each leaf strongly prefers state 0.
        int N = 4, K = 2;
        var unary = new[] {
            new[] { 0.5, 0.5 },
            new[] { 0.9, 0.1 },
            new[] { 0.9, 0.1 },
            new[] { 0.9, 0.1 }
        };
        var psi = Eye(2, 5.0, 1.0);
        var edges = new[] {
            new BeliefPropagation.Edge(0, 1, psi),
            new BeliefPropagation.Edge(0, 2, psi),
            new BeliefPropagation.Edge(0, 3, psi)
        };
        var r = BeliefPropagation.Run(N, K, unary, edges);
        Assert.True(r.Marginals[0][0] > 0.9, $"got {r.Marginals[0][0]}");
    }

    [Fact]
    public void Run_NotATree_Throws()
    {
        // 3 nodes, 3 edges = cycle.
        var unary = new[] { new[] { 0.5, 0.5 }, new[] { 0.5, 0.5 }, new[] { 0.5, 0.5 } };
        var psi = Eye(2, 2.0, 1.0);
        var edges = new[] {
            new BeliefPropagation.Edge(0, 1, psi),
            new BeliefPropagation.Edge(1, 2, psi),
            new BeliefPropagation.Edge(0, 2, psi)
        };
        Assert.Throws<ArgumentException>(() => BeliefPropagation.Run(3, 2, unary, edges));
    }

    [Fact]
    public void Run_Disconnected_Throws()
    {
        // 4 nodes but only 2 edges: tree edge count check fires.
        var unary = new[] { new[] { 0.5, 0.5 }, new[] { 0.5, 0.5 }, new[] { 0.5, 0.5 }, new[] { 0.5, 0.5 } };
        var psi = Eye(2, 2.0, 1.0);
        var edges = new[] {
            new BeliefPropagation.Edge(0, 1, psi),
            new BeliefPropagation.Edge(2, 3, psi)
        };
        Assert.Throws<ArgumentException>(() => BeliefPropagation.Run(4, 2, unary, edges));
    }

    [Fact]
    public void Run_Validates_NodeCount_DomainSize()
    {
        var unary = new[] { new[] { 0.5, 0.5 } };
        var edges = Array.Empty<BeliefPropagation.Edge>();
        Assert.Throws<ArgumentOutOfRangeException>(() => BeliefPropagation.Run(0, 2, unary, edges));
        Assert.Throws<ArgumentOutOfRangeException>(() => BeliefPropagation.Run(1, 0, unary, edges));
    }

    [Fact]
    public void Run_SingleNode_ReturnsNormalizedUnary()
    {
        var unary = new[] { new[] { 2.0, 1.0, 1.0 } };
        var r = BeliefPropagation.Run(1, 3, unary, Array.Empty<BeliefPropagation.Edge>());
        Assert.Equal(0.5, r.Marginals[0][0], 8);
        Assert.Equal(0.25, r.Marginals[0][1], 8);
        Assert.Equal(0.25, r.Marginals[0][2], 8);
    }
}
