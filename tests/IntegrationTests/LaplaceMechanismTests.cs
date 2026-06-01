using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class LaplaceMechanismTests
{
    [Fact]
    public void Privatize_AtMedianSample_NoiseIsZero()
    {
        // u=0.5 -> centered=0 -> noise = -b * 1 * ln(1) = 0.
        var r = LaplaceMechanism.Privatize(new[] { 10.0 }, sensitivity: 1, epsilon: 1, uniformSamples: new[] { 0.5 });
        Assert.Equal(10.0, r.NoisyValues[0], 9);
    }

    [Fact]
    public void Privatize_ScaleEqualsSensitivityOverEpsilon()
    {
        var r = LaplaceMechanism.Privatize(new[] { 0.0 }, sensitivity: 2, epsilon: 0.5,
            uniformSamples: new[] { 0.5 });
        Assert.Equal(4.0, r.Scale, 9);
    }

    [Fact]
    public void Privatize_LargerEpsilon_GivesSmallerScale()
    {
        var r1 = LaplaceMechanism.Privatize(new[] { 0.0 }, 1, 1, new[] { 0.5 });
        var r2 = LaplaceMechanism.Privatize(new[] { 0.0 }, 1, 10, new[] { 0.5 });
        Assert.True(r2.Scale < r1.Scale);
    }

    [Fact]
    public void Privatize_NegativeEpsilon_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            LaplaceMechanism.Privatize(new[] { 0.0 }, 1, -1, new[] { 0.5 }));
    }

    [Fact]
    public void Privatize_ZeroSensitivity_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            LaplaceMechanism.Privatize(new[] { 0.0 }, 0, 1, new[] { 0.5 }));
    }

    [Fact]
    public void Privatize_MismatchedSampleCount_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            LaplaceMechanism.Privatize(new[] { 0.0, 1.0 }, 1, 1, new[] { 0.5 }));
    }

    [Fact]
    public void Privatize_SampleOutsideOpenInterval_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            LaplaceMechanism.Privatize(new[] { 0.0 }, 1, 1, new[] { 0.0 }));
    }

    [Fact]
    public void Privatize_SymmetricSamples_ProduceOppositeNoise()
    {
        // u=0.25 and u=0.75 are reflections; noise must be equal in magnitude, opposite sign.
        var r1 = LaplaceMechanism.Privatize(new[] { 0.0 }, 1, 1, new[] { 0.25 });
        var r2 = LaplaceMechanism.Privatize(new[] { 0.0 }, 1, 1, new[] { 0.75 });
        Assert.Equal(-r1.NoisyValues[0], r2.NoisyValues[0], 9);
    }

    [Fact]
    public void Privatize_NullValues_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            LaplaceMechanism.Privatize(null!, 1, 1, new[] { 0.5 }));
    }

    [Fact]
    public void Privatize_ReasonContainsNamespace()
    {
        var r = LaplaceMechanism.Privatize(new[] { 0.0 }, 1, 1, new[] { 0.5 });
        Assert.Contains("VL.cog.laplace", r.Reason);
    }
}
