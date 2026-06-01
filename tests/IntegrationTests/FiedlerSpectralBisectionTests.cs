using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class FiedlerSpectralBisectionTests
{
    [Fact]
    public void Solve_TwoCluster_SeparatesCorrectly()
    {
        // 6 nodes: cluster A {0,1,2} fully connected, cluster B {3,4,5} fully connected,
        // single weak bridge 2-3 weight 0.01.
        int n = 6;
        var w = new double[n, n];
        for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) if (i != j) w[i, j] = 1;
        for (int i = 3; i < 6; i++) for (int j = 3; j < 6; j++) if (i != j) w[i, j] = 1;
        w[2, 3] = w[3, 2] = 0.01;
        var r = FiedlerSpectralBisection.Solve(w);
        // The bisection should split {0,1,2} from {3,4,5}.
        bool sideA = r.Side[0];
        Assert.Equal(sideA, r.Side[1]);
        Assert.Equal(sideA, r.Side[2]);
        Assert.NotEqual(sideA, r.Side[3]);
        Assert.Equal(r.Side[3], r.Side[4]);
        Assert.Equal(r.Side[3], r.Side[5]);
        // Fiedler value should be positive but small (algebraic connectivity).
        Assert.True(r.FiedlerValue > 0);
        Assert.True(r.FiedlerValue < 0.1);
    }

    [Fact]
    public void Solve_PathGraph_FiedlerNonZero()
    {
        // 4-node path; lambda_2 = 2 - sqrt(2) ≈ 0.586.
        var w = new double[4, 4];
        w[0, 1] = w[1, 0] = 1;
        w[1, 2] = w[2, 1] = 1;
        w[2, 3] = w[3, 2] = 1;
        var r = FiedlerSpectralBisection.Solve(w);
        Assert.InRange(r.FiedlerValue, 0.4, 0.8);
    }

    [Fact]
    public void Solve_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => FiedlerSpectralBisection.Solve(null!));
        Assert.Throws<ArgumentException>(() => FiedlerSpectralBisection.Solve(new double[1, 1]));
        Assert.Throws<ArgumentException>(() => FiedlerSpectralBisection.Solve(new double[2, 3]));
        var bad = new double[2, 2]; bad[0, 1] = -1;
        Assert.Throws<ArgumentOutOfRangeException>(() => FiedlerSpectralBisection.Solve(bad));
    }
}
