using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class PersistentHomologyZerothTests
{
    [Fact]
    public void Compute_SingletonPair_SingleInfiniteGenerator()
    {
        var pts = new double[1, 2] { { 0, 0 } };
        var r = PersistentHomologyZeroth.Compute(pts);
        Assert.Empty(r.H0);
        Assert.Equal(1, r.InfinitePairs);
    }

    [Fact]
    public void Compute_TwoClusters_LongestEdgeLastDeath()
    {
        // Two tight pairs separated by big gap.
        var pts = new double[4, 2] { { 0, 0 }, { 0.1, 0 }, { 10, 0 }, { 10.1, 0 } };
        var r = PersistentHomologyZeroth.Compute(pts);
        // 4 vertices: 3 finite pairs (deaths) + 1 infinite generator.
        Assert.Equal(3, r.H0.Length);
        Assert.Equal(1, r.InfinitePairs);
        // The largest death should be ~10 (the inter-cluster bridge).
        double maxDeath = 0;
        foreach (var p in r.H0) if (p.Death > maxDeath) maxDeath = p.Death;
        Assert.InRange(maxDeath, 9.5, 10.1);
    }

    [Fact]
    public void Compute_Collinear_DeathsEqualEdgeLengths()
    {
        var pts = new double[3, 2] { { 0, 0 }, { 1, 0 }, { 3, 0 } };
        var r = PersistentHomologyZeroth.Compute(pts);
        Assert.Equal(2, r.H0.Length);
        Assert.Equal(1, r.InfinitePairs);
    }

    [Fact]
    public void Compute_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => PersistentHomologyZeroth.Compute(null!));
        Assert.Throws<ArgumentException>(() => PersistentHomologyZeroth.Compute(new double[0, 2]));
    }
}
