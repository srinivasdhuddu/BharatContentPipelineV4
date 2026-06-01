using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class Exp3AdversarialBanditTests
{
    [Fact]
    public void Play_StochasticBestArm_ConvergesToBest()
    {
        // 3 arms. Arm 0 always reward 1, arm 1 reward 0, arm 2 reward 0.
        int T = 1000, K = 3;
        var R = new double[T][];
        for (int t = 0; t < T; t++) R[t] = new[] { 1.0, 0.0, 0.0 };
        double gamma = Math.Min(1.0, Math.Sqrt(K * Math.Log(K) / T));
        var r = Exp3AdversarialBandit.Play(R, gamma, seed: 42);
        // total reward >> uniform random expected (T/K = 333). Should be > 700 with optimal arm.
        Assert.True(r.TotalReward > T * 0.5);
    }

    [Fact]
    public void Play_DistributionsAreSimplex()
    {
        var R = new[] { new[] { 0.3, 0.7 }, new[] { 0.5, 0.5 } };
        var r = Exp3AdversarialBandit.Play(R, 0.1, seed: 1);
        for (int t = 0; t < r.Distributions.Count; t++)
        {
            double s = 0; for (int i = 0; i < r.Distributions[t].Length; i++) s += r.Distributions[t][i];
            Assert.Equal(1.0, s, 9);
            for (int i = 0; i < r.Distributions[t].Length; i++) Assert.True(r.Distributions[t][i] > 0);
        }
    }

    [Fact]
    public void Play_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => Exp3AdversarialBandit.Play(null!, 0.1));
        Assert.Throws<ArgumentException>(() => Exp3AdversarialBandit.Play(Array.Empty<double[]>(), 0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Exp3AdversarialBandit.Play(new[] { new[] { 0.5 } }, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Exp3AdversarialBandit.Play(new[] { new[] { 0.5 } }, 1.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => Exp3AdversarialBandit.Play(new[] { new[] { 1.5 } }, 0.5));
    }
}
