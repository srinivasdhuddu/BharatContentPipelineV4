using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class NormalisedCutPartitionerTests
{
    [Fact]
    public void Solve_TwoCluster_FindsMinNcut()
    {
        // Two K3 clusters with single weak bridge.
        int n = 6;
        var w = new double[n, n];
        for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) if (i != j) w[i, j] = 1;
        for (int i = 3; i < 6; i++) for (int j = 3; j < 6; j++) if (i != j) w[i, j] = 1;
        w[2, 3] = w[3, 2] = 0.01;
        var r = NormalisedCutPartitioner.Solve(w);
        // Expected split: cut = 0.01, volA = volB = 4 + 0.01 ≈ 4.01.
        // ncut = 0.01/4.01 + 0.01/4.01 ≈ 0.005.
        Assert.Equal(0.01, r.Cut, 9);
        Assert.True(r.Ncut < 0.01);
        bool sideA = r.Side[0];
        Assert.Equal(sideA, r.Side[1]);
        Assert.Equal(sideA, r.Side[2]);
        Assert.NotEqual(sideA, r.Side[3]);
    }

    [Fact]
    public void Solve_PathGraph_BalancedCut()
    {
        // 4-path: optimal Ncut splits into {0,1} vs {2,3}, cut = 1.
        var w = new double[4, 4];
        w[0, 1] = w[1, 0] = 1;
        w[1, 2] = w[2, 1] = 1;
        w[2, 3] = w[3, 2] = 1;
        var r = NormalisedCutPartitioner.Solve(w);
        Assert.Equal(1.0, r.Cut, 9);
        // volA = volB = 3 (1+2 or 2+1). ncut = 1/3 + 1/3 = 2/3.
        Assert.Equal(2.0 / 3.0, r.Ncut, 6);
    }

    [Fact]
    public void Solve_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => NormalisedCutPartitioner.Solve(null!));
        Assert.Throws<ArgumentException>(() => NormalisedCutPartitioner.Solve(new double[1, 1]));
    }
}
