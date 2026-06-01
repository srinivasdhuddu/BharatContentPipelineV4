using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class GradientDescentProjectorTests
{
    // f(x) = 0.5 * ||x - target||^2; grad = x - target; L = 1.
    private static Func<double[], double[]> QuadGrad(double[] target) =>
        x =>
        {
            var g = new double[x.Length];
            for (int i = 0; i < x.Length; i++) g[i] = x[i] - target[i];
            return g;
        };

    [Fact]
    public void Run_QuadraticConvergesToMinimizer()
    {
        var target = new[] { 1.0, -2.0, 0.5 };
        var r = GradientDescentProjector.Run(3, new double[3], QuadGrad(target), lipschitz: 1.0, iterations: 200);
        Assert.Equal(target[0], r.Weights[0], 6);
        Assert.Equal(target[1], r.Weights[1], 6);
        Assert.Equal(target[2], r.Weights[2], 6);
        Assert.True(r.FinalGradientNorm < 1e-6);
    }

    [Fact]
    public void Run_StepSizeIsOneOverL()
    {
        var r = GradientDescentProjector.Run(1, new double[1], QuadGrad(new[] { 0.0 }), lipschitz: 4.0, iterations: 0);
        Assert.Equal(0.25, r.StepSize, 9);
    }

    [Fact]
    public void Run_ZeroIterations_ReturnsInitial()
    {
        var init = new[] { 7.0, 8.0 };
        var r = GradientDescentProjector.Run(2, init, QuadGrad(new[] { 0.0, 0.0 }), 1.0, 0);
        Assert.Equal(7.0, r.Weights[0]);
        Assert.Equal(8.0, r.Weights[1]);
    }

    [Fact]
    public void Run_Validates_Inputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            GradientDescentProjector.Run(0, Array.Empty<double>(), QuadGrad(Array.Empty<double>()), 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            GradientDescentProjector.Run(2, new double[2], QuadGrad(new double[2]), 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            GradientDescentProjector.Run(2, new double[2], QuadGrad(new double[2]), 1, -1));
        Assert.Throws<ArgumentException>(() =>
            GradientDescentProjector.Run(2, new double[3], QuadGrad(new double[3]), 1, 1));
    }
}
