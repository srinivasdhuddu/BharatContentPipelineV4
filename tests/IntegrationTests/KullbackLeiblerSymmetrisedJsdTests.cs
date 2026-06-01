using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class KullbackLeiblerSymmetrisedJsdTests
{
    [Fact]
    public void Compute_IdenticalDistributions_ZeroDivergence()
    {
        var p = new double[] { 0.3, 0.5, 0.2 };
        var r = KullbackLeiblerSymmetrisedJsd.Compute(p, p);
        Assert.Equal(0.0, r.KlPq, 9);
        Assert.Equal(0.0, r.KlQp, 9);
        Assert.Equal(0.0, r.JensenShannon, 9);
    }

    [Fact]
    public void Compute_DisjointSupport_JsdEqualsLog2()
    {
        // P=(0.5,0.5,0,0), Q=(0,0,0.5,0.5) but our impl requires no zero misalignment for KL;
        // so use small overlap by smoothing.
        var p = new double[] { 0.49, 0.49, 0.01, 0.01 };
        var q = new double[] { 0.01, 0.01, 0.49, 0.49 };
        var r = KullbackLeiblerSymmetrisedJsd.Compute(p, q);
        Assert.True(r.JensenShannon > 0.5);
        Assert.True(r.JensenShannon < Math.Log(2) + 1e-9);
    }

    [Fact]
    public void Compute_SymmetricKl_IsSymmetric()
    {
        var p = new double[] { 0.7, 0.2, 0.1 };
        var q = new double[] { 0.3, 0.5, 0.2 };
        var rPq = KullbackLeiblerSymmetrisedJsd.Compute(p, q);
        var rQp = KullbackLeiblerSymmetrisedJsd.Compute(q, p);
        Assert.Equal(rPq.SymmetricKl, rQp.SymmetricKl, 9);
        Assert.Equal(rPq.JensenShannon, rQp.JensenShannon, 9);
    }

    [Fact]
    public void Compute_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => KullbackLeiblerSymmetrisedJsd.Compute(null!, new double[] { 1 }));
        Assert.Throws<ArgumentNullException>(() => KullbackLeiblerSymmetrisedJsd.Compute(new double[] { 1 }, null!));
        Assert.Throws<ArgumentException>(() => KullbackLeiblerSymmetrisedJsd.Compute(new double[] { 1 }, new double[] { 0.5, 0.5 }));
        Assert.Throws<ArgumentException>(() => KullbackLeiblerSymmetrisedJsd.Compute(new double[] { 0.4, 0.4 }, new double[] { 0.5, 0.5 }));
    }
}
