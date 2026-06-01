using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class UpperConfidenceBoundBanditTests
{
    private static IReadOnlyList<double>[] ConstantStreams(double[] means, int len)
    {
        var s = new IReadOnlyList<double>[means.Length];
        for (int i = 0; i < means.Length; i++)
        {
            var arr = new double[len];
            for (int k = 0; k < len; k++) arr[k] = means[i];
            s[i] = arr;
        }
        return s;
    }

    [Fact]
    public void Run_BestArmDominatesPullCount()
    {
        // 3 arms with constant rewards 0.9, 0.5, 0.1. Best is arm 0.
        var streams = ConstantStreams(new[] { 0.9, 0.5, 0.1 }, 200);
        var r = UpperConfidenceBoundBandit.Run(3, 200, streams);
        Assert.True(r.Pulls[0] > r.Pulls[1]);
        Assert.True(r.Pulls[0] > r.Pulls[2]);
        Assert.Equal(200, r.Pulls.Sum());
    }

    [Fact]
    public void Run_InitSweep_EachArmPulledOnce()
    {
        var streams = ConstantStreams(new[] { 0.5, 0.5, 0.5 }, 100);
        var r = UpperConfidenceBoundBandit.Run(3, 100, streams);
        // First three steps must be 0,1,2 in order (init sweep).
        Assert.Equal(0, r.ChoiceTrace[0]);
        Assert.Equal(1, r.ChoiceTrace[1]);
        Assert.Equal(2, r.ChoiceTrace[2]);
    }

    [Fact]
    public void Run_Validates_Inputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            UpperConfidenceBoundBandit.Run(0, 10, Array.Empty<IReadOnlyList<double>>()));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            UpperConfidenceBoundBandit.Run(3, 2, ConstantStreams(new[] { 0.1, 0.2, 0.3 }, 5)));
        Assert.Throws<ArgumentException>(() =>
            UpperConfidenceBoundBandit.Run(2, 10, ConstantStreams(new[] { 0.5, 0.5, 0.5 }, 10)));
    }

    [Fact]
    public void Run_RewardOutOfRange_Throws()
    {
        var streams = new IReadOnlyList<double>[] { new[] { 0.5, 1.1, 0.3 }, new[] { 0.4, 0.4, 0.4 } };
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            UpperConfidenceBoundBandit.Run(2, 5, streams));
    }

    [Fact]
    public void Run_EmpiricalMeans_MatchExpected()
    {
        // Arm 0 always 1.0, arm 1 always 0.0. After many rounds means should be exact.
        var streams = ConstantStreams(new[] { 1.0, 0.0 }, 50);
        var r = UpperConfidenceBoundBandit.Run(2, 30, streams);
        Assert.Equal(1.0, r.EmpiricalMeans[0], 9);
        Assert.Equal(0.0, r.EmpiricalMeans[1], 9);
    }
}
