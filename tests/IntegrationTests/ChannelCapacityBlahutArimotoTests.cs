using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class ChannelCapacityBlahutArimotoTests
{
    [Fact]
    public void Compute_NoiselessBinary_CapacityLog2()
    {
        // Identity channel capacity = log 2 nats = 0.693...
        var q = new double[2, 2] { { 1, 0 }, { 0, 1 } };
        var r = ChannelCapacityBlahutArimoto.Compute(q);
        Assert.InRange(r.Capacity, Math.Log(2) - 1e-4, Math.Log(2) + 1e-4);
        Assert.Equal(0.5, r.InputDistribution[0], 3);
        Assert.Equal(0.5, r.InputDistribution[1], 3);
    }

    [Fact]
    public void Compute_BinarySymmetric_CapacityFormula()
    {
        // BSC(p) capacity (nats) = log 2 - H_b(p).
        double p = 0.1;
        var q = new double[2, 2] { { 1 - p, p }, { p, 1 - p } };
        var r = ChannelCapacityBlahutArimoto.Compute(q, maxIter: 5000, tol: 1e-12);
        double Hb = -p * Math.Log(p) - (1 - p) * Math.Log(1 - p);
        double expected = Math.Log(2) - Hb;
        Assert.InRange(r.Capacity, expected - 1e-4, expected + 1e-4);
    }

    [Fact]
    public void Compute_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => ChannelCapacityBlahutArimoto.Compute(null!));
        Assert.Throws<ArgumentException>(() => ChannelCapacityBlahutArimoto.Compute(new double[2, 2] { { 0.5, 0.4 }, { 0.5, 0.5 } }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ChannelCapacityBlahutArimoto.Compute(new double[1, 1] { { 1 } }, maxIter: 0));
    }
}
