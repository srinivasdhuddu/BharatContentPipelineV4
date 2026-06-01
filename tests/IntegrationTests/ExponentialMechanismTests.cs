using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ExponentialMechanismTests
{
    [Fact]
    public void Select_ProbabilitiesSumToOne()
    {
        var r = ExponentialMechanism.Select(
            new[] { "a", "b", "c" }, new[] { 1.0, 2.0, 3.0 },
            sensitivityU: 1, epsilon: 1, uniformSample: 0.5);
        Assert.Equal(1.0, r.Probabilities.Sum(), 9);
    }

    [Fact]
    public void Select_HigherUtility_HasHigherProbability()
    {
        var r = ExponentialMechanism.Select(
            new[] { "low", "high" }, new[] { 0.0, 5.0 },
            sensitivityU: 1, epsilon: 2, uniformSample: 0.5);
        Assert.True(r.Probabilities[1] > r.Probabilities[0]);
    }

    [Fact]
    public void Select_LowerSampleHitsFirstBucket()
    {
        // With huge epsilon, mass concentrates on top utility; sample 0.001 still picks top
        // because cumulative ordering follows index.
        var r = ExponentialMechanism.Select(
            new[] { "a", "b" }, new[] { 1.0, 1.0 },
            sensitivityU: 1, epsilon: 0.1, uniformSample: 0.001);
        Assert.Equal(0, r.SelectedIndex);
    }

    [Fact]
    public void Select_LargeEpsilon_PicksMaxUtility()
    {
        var r = ExponentialMechanism.Select(
            new[] { "a", "b", "c" }, new[] { 0.0, 10.0, 1.0 },
            sensitivityU: 1, epsilon: 100, uniformSample: 0.5);
        Assert.Equal("b", r.Selected);
    }

    [Fact]
    public void Select_ZeroEpsilon_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ExponentialMechanism.Select(new[] { "a" }, new[] { 1.0 }, 1, 0, 0.5));
    }

    [Fact]
    public void Select_NegativeSensitivity_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ExponentialMechanism.Select(new[] { "a" }, new[] { 1.0 }, -1, 1, 0.5));
    }

    [Fact]
    public void Select_MismatchedUtilities_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            ExponentialMechanism.Select(new[] { "a", "b" }, new[] { 1.0 }, 1, 1, 0.5));
    }

    [Fact]
    public void Select_SampleOutOfRange_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ExponentialMechanism.Select(new[] { "a" }, new[] { 1.0 }, 1, 1, 1.0));
    }

    [Fact]
    public void Select_EqualUtilities_UniformDistribution()
    {
        var r = ExponentialMechanism.Select(
            new[] { "a", "b", "c", "d" }, new[] { 1.0, 1.0, 1.0, 1.0 },
            sensitivityU: 1, epsilon: 1, uniformSample: 0.0);
        Assert.All(r.Probabilities, p => Assert.Equal(0.25, p, 9));
    }

    [Fact]
    public void Select_NullCandidates_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            ExponentialMechanism.Select<string>(null!, new[] { 1.0 }, 1, 1, 0.5));
    }
}
