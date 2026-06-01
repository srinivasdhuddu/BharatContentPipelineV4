using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class GibbsSamplerBinaryMrfTests
{
    [Fact]
    public void Sample_StrongPositiveField_MeanCloseToOne()
    {
        var h = new double[] { 5, 5, 5 };
        var J = new double[3, 3];
        var r = GibbsSamplerBinaryMrf.Sample(h, J, sweeps: 200, seed: 0);
        for (int i = 0; i < 3; i++) Assert.True(r.EmpiricalMean[i] > 0.9, $"site {i} mean {r.EmpiricalMean[i]}");
    }

    [Fact]
    public void Sample_StrongNegativeField_MeanCloseToZero()
    {
        var h = new double[] { -5, -5 };
        var J = new double[2, 2];
        var r = GibbsSamplerBinaryMrf.Sample(h, J, sweeps: 200, seed: 0);
        for (int i = 0; i < 2; i++) Assert.True(r.EmpiricalMean[i] < 0.1);
    }

    [Fact]
    public void Sample_FerromagneticCoupling_AlignsSpins()
    {
        // No external field, strong positive J -> sites become correlated; both means similar.
        var h = new double[] { 0, 0 };
        var J = new double[2, 2] { { 0, 5 }, { 5, 0 } };
        var r = GibbsSamplerBinaryMrf.Sample(h, J, sweeps: 1000, seed: 1);
        Assert.Equal(r.EmpiricalMean[0], r.EmpiricalMean[1], 1);
    }

    [Fact]
    public void Sample_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => GibbsSamplerBinaryMrf.Sample(null!, new double[1, 1], 10));
        Assert.Throws<ArgumentNullException>(() => GibbsSamplerBinaryMrf.Sample(new double[1], null!, 10));
        Assert.Throws<ArgumentException>(() => GibbsSamplerBinaryMrf.Sample(Array.Empty<double>(), new double[0, 0], 10));
        Assert.Throws<ArgumentException>(() => GibbsSamplerBinaryMrf.Sample(new double[2], new double[3, 3], 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => GibbsSamplerBinaryMrf.Sample(new double[1], new double[1, 1], 0));
    }
}
