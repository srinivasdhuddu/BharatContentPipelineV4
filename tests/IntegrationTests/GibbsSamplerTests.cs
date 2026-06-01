using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class GibbsSamplerTests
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
    public void Run_DeterministicSeed_Reproducible()
    {
        var unary = new[] { new[] { 0.5, 0.5 }, new[] { 0.5, 0.5 } };
        var edges = new[] { new GibbsSampler.Edge(0, 1, Eye(2, 5.0, 1.0)) };
        var r1 = GibbsSampler.Run(2, 2, unary, edges, 200, 50, 42UL);
        var r2 = GibbsSampler.Run(2, 2, unary, edges, 200, 50, 42UL);
        Assert.Equal(r1.FinalAssignment, r2.FinalAssignment);
        for (int i = 0; i < 2; i++)
            for (int k = 0; k < 2; k++)
                Assert.Equal(r1.EmpiricalMarginals[i][k], r2.EmpiricalMarginals[i][k], 12);
    }

    [Fact]
    public void Run_StrongAgreement_MarginalsConcentrate()
    {
        // Strong attractive pairwise potential pushes both nodes to same state; with uniform prior
        // both states are symmetric, but marginals should be valid distributions.
        var unary = new[] { new[] { 0.9, 0.1 }, new[] { 0.5, 0.5 } };
        var edges = new[] { new GibbsSampler.Edge(0, 1, Eye(2, 10.0, 1.0)) };
        var r = GibbsSampler.Run(2, 2, unary, edges, 5000, 1000, 7UL);
        Assert.Equal(1.0, r.EmpiricalMarginals[0].Sum(), 12);
        Assert.Equal(1.0, r.EmpiricalMarginals[1].Sum(), 12);
        // Node 1 should also concentrate on state 0 due to attractive coupling.
        Assert.True(r.EmpiricalMarginals[1][0] > 0.7, $"got {r.EmpiricalMarginals[1][0]}");
    }

    [Fact]
    public void Run_AllPriorMass_InitialAssignmentIsArgmax()
    {
        // No edges; unary completely determines distribution.
        var unary = new[] { new[] { 0.1, 0.9 }, new[] { 0.8, 0.2 } };
        var edges = Array.Empty<GibbsSampler.Edge>();
        var r = GibbsSampler.Run(2, 2, unary, edges, 100, 10, 1UL);
        // Without edges the conditional reduces to unary; argmax should dominate marginal.
        Assert.True(r.EmpiricalMarginals[0][1] > 0.8);
        Assert.True(r.EmpiricalMarginals[1][0] > 0.7);
    }

    [Fact]
    public void Run_Validates_Iterations_BurnIn()
    {
        var unary = new[] { new[] { 0.5, 0.5 } };
        var edges = Array.Empty<GibbsSampler.Edge>();
        Assert.Throws<ArgumentOutOfRangeException>(() => GibbsSampler.Run(1, 2, unary, edges, 0, 0, 1UL));
        Assert.Throws<ArgumentOutOfRangeException>(() => GibbsSampler.Run(1, 2, unary, edges, 10, 10, 1UL));
        Assert.Throws<ArgumentOutOfRangeException>(() => GibbsSampler.Run(1, 2, unary, edges, 10, -1, 1UL));
    }

    [Fact]
    public void Run_NegativeUnary_Throws()
    {
        var unary = new[] { new[] { -0.1, 1.1 } };
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            GibbsSampler.Run(1, 2, unary, Array.Empty<GibbsSampler.Edge>(), 10, 1, 1UL));
    }

    [Fact]
    public void Run_DifferentSeeds_DifferentTrajectories()
    {
        var unary = new[] { new[] { 0.5, 0.5 }, new[] { 0.5, 0.5 } };
        var edges = new[] { new GibbsSampler.Edge(0, 1, Eye(2, 1.0, 1.0)) }; // uniform pairwise
        var r1 = GibbsSampler.Run(2, 2, unary, edges, 50, 5, 1UL);
        var r2 = GibbsSampler.Run(2, 2, unary, edges, 50, 5, 999UL);
        // Different seeds should not produce identical empirical marginals here.
        bool same = true;
        for (int i = 0; i < 2 && same; i++)
            for (int k = 0; k < 2 && same; k++)
                if (Math.Abs(r1.EmpiricalMarginals[i][k] - r2.EmpiricalMarginals[i][k]) > 1e-12) same = false;
        Assert.False(same);
    }
}
