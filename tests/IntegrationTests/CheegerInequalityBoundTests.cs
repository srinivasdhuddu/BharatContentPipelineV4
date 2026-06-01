using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class CheegerInequalityBoundTests
{
    [Fact]
    public void Compute_TwoCluster_BoundsHold()
    {
        // Two K3 clusters with weak bridge.
        int n = 6;
        var w = new double[n, n];
        for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) if (i != j) w[i, j] = 1;
        for (int i = 3; i < 6; i++) for (int j = 3; j < 6; j++) if (i != j) w[i, j] = 1;
        w[2, 3] = w[3, 2] = 0.01;
        var r = CheegerInequalityBound.Compute(w);
        // lambda2 should be small.
        Assert.True(r.Lambda2 > 0);
        Assert.True(r.Lambda2 < 0.1);
        // Cheeger: lambda2/2 <= phi <= sqrt(2 * lambda2)
        Assert.True(r.Conductance >= r.LowerBound - 1e-9);
        Assert.True(r.Conductance <= r.UpperBound + 1e-9);
    }

    [Fact]
    public void Compute_K4_BoundsHold()
    {
        // K4: lambda2 = 4 (for unweighted, normalised lambda2 = 4/3 actually, let's just check bounds).
        var w = new double[4, 4];
        for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++) if (i != j) w[i, j] = 1;
        var r = CheegerInequalityBound.Compute(w);
        Assert.True(r.Lambda2 > 0);
        Assert.True(r.Conductance >= r.LowerBound - 1e-9);
        Assert.True(r.Conductance <= r.UpperBound + 1e-9);
    }

    [Fact]
    public void Compute_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => CheegerInequalityBound.Compute(null!));
        Assert.Throws<ArgumentException>(() => CheegerInequalityBound.Compute(new double[1, 1]));
        var bad = new double[2, 2]; bad[0, 1] = -1;
        Assert.Throws<ArgumentOutOfRangeException>(() => CheegerInequalityBound.Compute(bad));
    }
}
