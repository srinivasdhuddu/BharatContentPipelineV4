using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class GaussianMechanismTests
{
    [Fact]
    public void Sigma_Matches_Formula()
    {
        double sigma = GaussianMechanism.RequiredSigma(l2Sensitivity: 1.0, epsilon: 0.5, delta: 1e-5);
        double expected = Math.Sqrt(2.0 * Math.Log(1.25 / 1e-5)) * 1.0 / 0.5;
        Assert.Equal(expected, sigma, 9);
    }

    [Fact]
    public void Release_NoisyClose_ToTruth_OnAverage()
    {
        // Average over many seeds reduces to truth.
        double sum = 0;
        for (int s = 1; s <= 200; s++)
            sum += GaussianMechanism.Release(trueAnswer: 10.0, l2Sensitivity: 1.0, epsilon: 1.0, delta: 1e-5, seed: s).NoisyAnswer;
        double mean = sum / 200;
        Assert.InRange(mean, 9.0, 11.0);
    }

    [Fact]
    public void Release_DeterministicGivenSeed()
    {
        var a = GaussianMechanism.Release(5.0, 1.0, 1.0, 1e-5, seed: 42).NoisyAnswer;
        var b = GaussianMechanism.Release(5.0, 1.0, 1.0, 1e-5, seed: 42).NoisyAnswer;
        Assert.Equal(a, b);
    }

    [Fact]
    public void Validates_Inputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => GaussianMechanism.RequiredSigma(0, 1.0, 1e-5));
        Assert.Throws<ArgumentOutOfRangeException>(() => GaussianMechanism.RequiredSigma(1.0, 0, 1e-5));
        Assert.Throws<ArgumentOutOfRangeException>(() => GaussianMechanism.RequiredSigma(1.0, 1.0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => GaussianMechanism.RequiredSigma(1.0, 1.0, 1.0));
    }
}
