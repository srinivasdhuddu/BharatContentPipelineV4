using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ExpertHedgeAggregatorTests
{
    [Fact]
    public void Run_BestExpertEmerges_HighWeight()
    {
        // 3 experts; expert 0 has loss 0 every round, others 1.
        int T = 100;
        var losses = new List<double[]>();
        for (int t = 0; t < T; t++) losses.Add(new[] { 0.0, 1.0, 1.0 });
        double eta = Math.Sqrt(Math.Log(3.0) / T);
        var r = ExpertHedgeAggregator.Run(3, losses, eta);
        Assert.True(r.Weights[0] > 0.99, $"got {r.Weights[0]}");
        Assert.Equal(1.0, r.Weights.Sum(), 9);
    }

    [Fact]
    public void Run_UniformLosses_PreservesUniformWeights()
    {
        var losses = new List<double[]>();
        for (int t = 0; t < 20; t++) losses.Add(new[] { 0.5, 0.5, 0.5 });
        var r = ExpertHedgeAggregator.Run(3, losses, 0.5);
        Assert.Equal(1.0 / 3, r.Weights[0], 9);
        Assert.Equal(1.0 / 3, r.Weights[1], 9);
        Assert.Equal(1.0 / 3, r.Weights[2], 9);
    }

    [Fact]
    public void Run_RegretBound_Holds()
    {
        // Adversarial losses; check algorithm loss is at most best-expert + sqrt(2 T ln N).
        int N = 4, T = 200;
        var rng = new Random(1234);
        var losses = new List<double[]>();
        var cum = new double[N];
        for (int t = 0; t < T; t++)
        {
            var l = new double[N];
            for (int i = 0; i < N; i++) { l[i] = rng.NextDouble(); cum[i] += l[i]; }
            losses.Add(l);
        }
        double eta = Math.Sqrt(Math.Log(N) / T);
        var r = ExpertHedgeAggregator.Run(N, losses, eta);
        double bestLoss = cum.Min();
        double bound = bestLoss + Math.Sqrt(2.0 * T * Math.Log(N)) + 1e-6;
        Assert.True(r.TotalLoss <= bound, $"alg={r.TotalLoss}, best={bestLoss}, bound={bound}");
    }

    [Fact]
    public void Run_Validates_Bounds()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ExpertHedgeAggregator.Run(2, new[] { new[] { 0.5, 0.5 } }, 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ExpertHedgeAggregator.Run(2, new[] { new[] { -0.1, 0.5 } }, 0.5));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ExpertHedgeAggregator.Run(2, new[] { new[] { 1.1, 0.5 } }, 0.5));
    }

    [Fact]
    public void Run_ZeroRounds_KeepsUniform()
    {
        var r = ExpertHedgeAggregator.Run(3, Array.Empty<double[]>(), 0.5);
        Assert.Equal(1.0 / 3, r.Weights[0], 9);
        Assert.Equal(0, r.Rounds);
        Assert.Equal(0, r.TotalLoss);
    }
}
