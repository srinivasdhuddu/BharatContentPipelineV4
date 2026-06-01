using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class BettiNumberCounterTests
{
    [Fact]
    public void Compute_SingleTriangle_Beta0OneBeta1Zero()
    {
        // Filled triangle: V=3, E=3, T=1; chi=1, beta0=1, beta1=0.
        var edges = new int[][] { new[] { 0, 1 }, new[] { 1, 2 }, new[] { 0, 2 } };
        var tris = new int[][] { new[] { 0, 1, 2 } };
        var r = BettiNumberCounter.Compute(3, edges, tris);
        Assert.Equal(1, r.Beta0);
        Assert.Equal(0, r.Beta1);
        Assert.Equal(1, r.EulerCharacteristic);
    }

    [Fact]
    public void Compute_EmptyTriangle_DetectsLoop()
    {
        // Cycle without filling: V=3, E=3, T=0; chi=0, beta0=1, beta1=1.
        var edges = new int[][] { new[] { 0, 1 }, new[] { 1, 2 }, new[] { 0, 2 } };
        var tris = Array.Empty<int[]>();
        var r = BettiNumberCounter.Compute(3, edges, tris);
        Assert.Equal(1, r.Beta0);
        Assert.Equal(1, r.Beta1);
    }

    [Fact]
    public void Compute_TwoComponents_Beta0Two()
    {
        var edges = new int[][] { new[] { 0, 1 }, new[] { 2, 3 } };
        var r = BettiNumberCounter.Compute(4, edges, Array.Empty<int[]>());
        Assert.Equal(2, r.Beta0);
        Assert.Equal(0, r.Beta1);
    }

    [Fact]
    public void Compute_Validates_Inputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BettiNumberCounter.Compute(0, Array.Empty<int[]>(), Array.Empty<int[]>()));
        Assert.Throws<ArgumentNullException>(() => BettiNumberCounter.Compute(2, null!, Array.Empty<int[]>()));
        Assert.Throws<ArgumentNullException>(() => BettiNumberCounter.Compute(2, Array.Empty<int[]>(), null!));
        Assert.Throws<ArgumentException>(() => BettiNumberCounter.Compute(2, new int[][] { new[] { 0, 1, 2 } }, Array.Empty<int[]>()));
        Assert.Throws<ArgumentOutOfRangeException>(() => BettiNumberCounter.Compute(2, new int[][] { new[] { 0, 5 } }, Array.Empty<int[]>()));
    }
}
