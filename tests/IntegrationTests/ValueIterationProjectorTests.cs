using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ValueIterationProjectorTests
{
    // 2-state MDP: state 0 has actions [stay->0, move->1]; state 1 is absorbing with high reward.
    // R[s][a]; T[s][a][s'].
    private static (double[][] R, double[][][] T) BuildSimpleMdp()
    {
        var R = new[]
        {
            new[] { 0.0, 0.0 }, // state 0: stay=0, move=0
            new[] { 1.0, 1.0 }  // state 1: any action gives +1
        };
        var T = new double[][][]
        {
            new double[][] { new[] { 1.0, 0.0 }, new[] { 0.0, 1.0 } }, // state 0: stay->0, move->1
            new double[][] { new[] { 0.0, 1.0 }, new[] { 0.0, 1.0 } }  // state 1: absorbing
        };
        return (R, T);
    }

    [Fact]
    public void Run_ConvergesAndPrefersMove()
    {
        var (R, T) = BuildSimpleMdp();
        var r = ValueIterationProjector.Run(R, T, gamma: 0.9);
        Assert.True(r.Converged);
        // V[1] = 1 / (1 - 0.9) = 10
        Assert.Equal(10.0, r.Values[1], 4);
        // V[0] = 0.9 * V[1] = 9
        Assert.Equal(9.0, r.Values[0], 4);
        Assert.Equal(1, r.GreedyPolicy[0]); // move
    }

    [Fact]
    public void Run_GammaZero_ReducesToImmediateReward()
    {
        var (R, T) = BuildSimpleMdp();
        var r = ValueIterationProjector.Run(R, T, gamma: 0.0);
        Assert.Equal(0.0, r.Values[0], 9);
        Assert.Equal(1.0, r.Values[1], 9);
    }

    [Fact]
    public void Run_Validates_Inputs()
    {
        var (R, T) = BuildSimpleMdp();
        Assert.Throws<ArgumentOutOfRangeException>(() => ValueIterationProjector.Run(R, T, gamma: 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => ValueIterationProjector.Run(R, T, gamma: -0.1));
        // Bad transitions: row not summing to 1.
        var Tbad = new double[][][] { new double[][] { new[] { 0.5, 0.0 }, new[] { 0.0, 1.0 } }, new double[][] { new[] { 0.0, 1.0 }, new[] { 0.0, 1.0 } } };
        Assert.Throws<ArgumentException>(() => ValueIterationProjector.Run(R, Tbad, 0.5));
    }
}
