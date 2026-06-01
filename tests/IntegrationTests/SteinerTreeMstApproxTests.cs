using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class SteinerTreeMstApproxTests
{
    [Fact]
    public void Solve_Path_TerminalsAtEnds_FullPath()
    {
        // 4-node path: 0-1-2-3, all weight 1. Terminals {0,3}; metric closure dist=3.
        int n = 4;
        var g = new double[n, n];
        for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) g[i, j] = double.PositiveInfinity;
        for (int i = 0; i < n; i++) g[i, i] = 0;
        g[0, 1] = g[1, 0] = 1;
        g[1, 2] = g[2, 1] = 1;
        g[2, 3] = g[3, 2] = 1;
        var r = SteinerTreeMstApprox.Solve(g, new[] { 0, 3 });
        Assert.Equal(3.0, r.Weight, 9);
        Assert.Single(r.Edges);
    }

    [Fact]
    public void Solve_Star_TerminalsAtLeaves_TreeWeight()
    {
        // Star: center 0 connects to 1,2,3 with weight 1 each. Terminals {1,2,3}.
        // Metric dist(1,2)=2, dist(2,3)=2, dist(1,3)=2. MST weight = 4 (any 2 edges).
        // Actual Steiner tree = star = 3, so 2-approx bound: 4 <= 2(1-1/3)*3 = 4. OK.
        int n = 4;
        var g = new double[n, n];
        for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) g[i, j] = double.PositiveInfinity;
        for (int i = 0; i < n; i++) g[i, i] = 0;
        for (int i = 1; i <= 3; i++) { g[0, i] = 1; g[i, 0] = 1; }
        var r = SteinerTreeMstApprox.Solve(g, new[] { 1, 2, 3 });
        Assert.Equal(4.0, r.Weight, 9);
        Assert.Equal(2, r.Edges.Count);
    }

    [Fact]
    public void Solve_SingleTerminal_ZeroWeight()
    {
        var g = new double[2, 2];
        var r = SteinerTreeMstApprox.Solve(g, new[] { 0 });
        Assert.Equal(0.0, r.Weight);
        Assert.Empty(r.Edges);
    }

    [Fact]
    public void Solve_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => SteinerTreeMstApprox.Solve(null!, new[] { 0 }));
        Assert.Throws<ArgumentNullException>(() => SteinerTreeMstApprox.Solve(new double[1, 1], null!));
        Assert.Throws<ArgumentException>(() => SteinerTreeMstApprox.Solve(new double[0, 0], new[] { 0 }));
        Assert.Throws<ArgumentException>(() => SteinerTreeMstApprox.Solve(new double[1, 1], Array.Empty<int>()));
        Assert.Throws<ArgumentOutOfRangeException>(() => SteinerTreeMstApprox.Solve(new double[2, 2], new[] { 5 }));
    }
}
