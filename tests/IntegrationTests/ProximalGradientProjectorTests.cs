using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ProximalGradientProjectorTests
{
    // f(x) = 0.5 * sum (x - target)^2; grad = x - target; L = 1.
    private static Func<double[], double[]> QuadGrad(double[] target) =>
        x =>
        {
            var g = new double[x.Length];
            for (int i = 0; i < x.Length; i++) g[i] = x[i] - target[i];
            return g;
        };

    [Fact]
    public void Run_NoL1_ConvergesToTarget()
    {
        var target = new[] { 1.0, 2.0 };
        var r = ProximalGradientProjector.Run(2, new double[2], QuadGrad(target), 1.0, l1: 0.0, iterations: 100);
        Assert.Equal(target[0], r.Weights[0], 5);
        Assert.Equal(target[1], r.Weights[1], 5);
    }

    [Fact]
    public void Run_LargeL1_DrivesSmallCoefficientsToZero()
    {
        // Target has small entries; L1 = 1 should soft-threshold them to zero.
        var target = new[] { 0.1, 0.2, 5.0 };
        var r = ProximalGradientProjector.Run(3, new double[3], QuadGrad(target), 1.0, l1: 1.0, iterations: 200);
        Assert.Equal(0.0, r.Weights[0]);
        Assert.Equal(0.0, r.Weights[1]);
        // Big coefficient survives, shrunk by lambda1 toward 5 - 1 = 4.
        Assert.True(r.Weights[2] > 3.5 && r.Weights[2] < 4.5, $"got {r.Weights[2]}");
        Assert.Equal(1, r.NonZeroCount);
    }

    [Fact]
    public void Run_StepSizeIsOneOverL()
    {
        var r = ProximalGradientProjector.Run(1, new double[1], QuadGrad(new[] { 0.0 }), 2.0, 0.0, 0);
        Assert.Equal(0.5, r.StepSize, 9);
    }

    [Fact]
    public void Run_Validates_Inputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ProximalGradientProjector.Run(0, Array.Empty<double>(), QuadGrad(Array.Empty<double>()), 1, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ProximalGradientProjector.Run(2, new double[2], QuadGrad(new double[2]), 1, -0.1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ProximalGradientProjector.Run(2, new double[2], QuadGrad(new double[2]), 0, 0, 1));
        Assert.Throws<ArgumentException>(() =>
            ProximalGradientProjector.Run(2, new double[3], QuadGrad(new double[3]), 1, 0, 1));
    }
}
