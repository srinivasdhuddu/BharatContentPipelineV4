using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class ReportNoisyMaxTests
{
    [Fact]
    public void Select_ReturnsTrueArgmax_OnLowNoise()
    {
        var scores = new double[] { 1, 2, 100, 3, 4 };
        var r = ReportNoisyMax.Select(scores, sensitivity: 1.0, epsilon: 5.0, seed: 1);
        Assert.Equal(2, r.SelectedIndex);
    }

    [Fact]
    public void Select_NoisyScores_LengthMatches()
    {
        var scores = new double[] { 0, 0, 0, 0 };
        var r = ReportNoisyMax.Select(scores, 1.0, 1.0, seed: 5);
        Assert.Equal(scores.Length, r.NoisyScores.Length);
    }

    [Fact]
    public void Select_DeterministicGivenSeed()
    {
        var scores = new double[] { 1, 2, 3, 4 };
        var a = ReportNoisyMax.Select(scores, 1.0, 0.1, seed: 99);
        var b = ReportNoisyMax.Select(scores, 1.0, 0.1, seed: 99);
        Assert.Equal(a.SelectedIndex, b.SelectedIndex);
    }

    [Fact]
    public void Select_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => ReportNoisyMax.Select(null!, 1.0, 1.0, 0));
        Assert.Throws<ArgumentException>(() => ReportNoisyMax.Select(Array.Empty<double>(), 1.0, 1.0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ReportNoisyMax.Select(new double[] { 1 }, 0, 1.0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ReportNoisyMax.Select(new double[] { 1 }, 1.0, 0, 0));
    }
}
