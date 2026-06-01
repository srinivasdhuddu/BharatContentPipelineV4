using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class NesterovAcceleratedGdTests
{
    private static Func<double[], double[]> QuadGrad(double[] target) =>
        x =>
        {
            var g = new double[x.Length];
            for (int i = 0; i < x.Length; i++) g[i] = x[i] - target[i];
            return g;
        };

    [Fact]
    public void Run_ConvergesToMinimizer()
    {
        var target = new[] { 1.0, -2.0 };
        var r = NesterovAcceleratedGd.Run(2, new double[2], QuadGrad(target), 1.0, 100);
        Assert.Equal(target[0], r.Weights[0], 5);
        Assert.Equal(target[1], r.Weights[1], 5);
    }

    [Fact]
    public void Run_FasterThanPlainGd_SmallBudget()
    {
        // With overestimate L=10 (step=0.1), plain GD shrinks residual by 0.9 per iter.
        // NAG accelerates and should reach a smaller residual at the same budget.
        var target = new[] { 5.0 };
        int T = 20;
        double L = 10.0;
        var nag = NesterovAcceleratedGd.Run(1, new double[1], QuadGrad(target), L, T);
        var gd = GradientDescentProjector.Run(1, new double[1], QuadGrad(target), L, T);
        double residNag = Math.Abs(nag.Weights[0] - target[0]);
        double residGd = Math.Abs(gd.Weights[0] - target[0]);
        Assert.True(residNag < residGd, $"NAG resid={residNag}, GD resid={residGd}");
    }

    [Fact]
    public void Run_ZeroIterations_ReturnsInitial()
    {
        var init = new[] { 3.0 };
        var r = NesterovAcceleratedGd.Run(1, init, QuadGrad(new[] { 0.0 }), 1.0, 0);
        Assert.Equal(3.0, r.Weights[0]);
    }

    [Fact]
    public void Run_Validates_Inputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            NesterovAcceleratedGd.Run(0, Array.Empty<double>(), QuadGrad(Array.Empty<double>()), 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            NesterovAcceleratedGd.Run(2, new double[2], QuadGrad(new double[2]), -1, 1));
        Assert.Throws<ArgumentException>(() =>
            NesterovAcceleratedGd.Run(2, new double[3], QuadGrad(new double[3]), 1, 1));
    }
}
