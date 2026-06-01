using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class PolicyIterationProjectorTests
{
    private static (double[][] R, double[][][] T) BuildSimpleMdp()
    {
        var R = new[]
        {
            new[] { 0.0, 0.0 },
            new[] { 1.0, 1.0 }
        };
        var T = new double[][][]
        {
            new double[][] { new[] { 1.0, 0.0 }, new[] { 0.0, 1.0 } },
            new double[][] { new[] { 0.0, 1.0 }, new[] { 0.0, 1.0 } }
        };
        return (R, T);
    }

    [Fact]
    public void Run_FindsOptimalPolicyAndValues()
    {
        var (R, T) = BuildSimpleMdp();
        var r = PolicyIterationProjector.Run(R, T, gamma: 0.9);
        Assert.True(r.Converged);
        Assert.Equal(1, r.Policy[0]);
        Assert.Equal(9.0, r.Values[0], 4);
        Assert.Equal(10.0, r.Values[1], 4);
    }

    [Fact]
    public void Run_AgreesWithValueIteration()
    {
        var (R, T) = BuildSimpleMdp();
        var pi = PolicyIterationProjector.Run(R, T, gamma: 0.8);
        var vi = ValueIterationProjector.Run(R, T, gamma: 0.8);
        for (int s = 0; s < 2; s++)
        {
            Assert.Equal(vi.Values[s], pi.Values[s], 4);
            Assert.Equal(vi.GreedyPolicy[s], pi.Policy[s]);
        }
    }

    [Fact]
    public void Run_Validates_Inputs()
    {
        var (R, T) = BuildSimpleMdp();
        Assert.Throws<ArgumentOutOfRangeException>(() => PolicyIterationProjector.Run(R, T, gamma: 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => PolicyIterationProjector.Run(R, T, gamma: 0.5, evalTolerance: 0));
    }
}
