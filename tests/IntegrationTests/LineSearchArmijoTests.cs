using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class LineSearchArmijoTests
{
    // f(x) = 0.5 * ||x||^2; grad = x.
    private static double Quad(double[] x)
    {
        double s = 0;
        for (int i = 0; i < x.Length; i++) s += x[i] * x[i];
        return 0.5 * s;
    }

    [Fact]
    public void Run_AcceptsFullStepOnQuadratic()
    {
        var x = new[] { 2.0 };
        var grad = new[] { 2.0 };
        var dir = new[] { -2.0 }; // -grad
        var r = LineSearchArmijo.Run(x, dir, grad, Quad, initialStep: 0.5, c1: 1e-4, shrink: 0.5);
        // f(x + 0.5*(-2)) = f(1) = 0.5 <= f(2) + 1e-4*0.5*(-4)=2-2e-4 -> accepted at first try.
        Assert.True(r.Accepted);
        Assert.Equal(0, r.Backtracks);
        Assert.Equal(0.5, r.StepSize, 9);
    }

    [Fact]
    public void Run_BacktracksUntilSufficientDecrease()
    {
        // Use too-large initial step: at x=1, dir=-2 (descent), step=2 gives x'=-3, f=4.5 > f(1)=0.5 -> reject.
        // Halve: step=1 -> x'=-1, f=0.5; need <= 0.5 + 1e-4*1*(-2) = 0.5 - 2e-4 -> reject.
        // Halve: step=0.5 -> x'=0, f=0; condition 0 <= 0.5 + 1e-4*0.5*(-2) = 0.4999 -> accept.
        var x = new[] { 1.0 };
        var grad = new[] { 1.0 };
        var dir = new[] { -2.0 };
        var r = LineSearchArmijo.Run(x, dir, grad, Quad, initialStep: 2.0, c1: 1e-4, shrink: 0.5);
        Assert.True(r.Accepted);
        Assert.True(r.Backtracks >= 1);
        // After acceptance accepted value should be lower than initial.
        Assert.True(r.AcceptedValue <= r.InitialValue);
    }

    [Fact]
    public void Run_NonDescentDirection_Throws()
    {
        var x = new[] { 1.0 };
        var grad = new[] { 1.0 };
        var dir = new[] { 1.0 }; // +grad => not descent
        Assert.Throws<ArgumentException>(() =>
            LineSearchArmijo.Run(x, dir, grad, Quad));
    }

    [Fact]
    public void Run_Validates_Inputs()
    {
        var x = new[] { 1.0 };
        Assert.Throws<ArgumentException>(() =>
            LineSearchArmijo.Run(x, new[] { -1.0, 0.0 }, new[] { 1.0 }, Quad));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            LineSearchArmijo.Run(x, new[] { -1.0 }, new[] { 1.0 }, Quad, initialStep: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            LineSearchArmijo.Run(x, new[] { -1.0 }, new[] { 1.0 }, Quad, c1: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            LineSearchArmijo.Run(x, new[] { -1.0 }, new[] { 1.0 }, Quad, c1: 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            LineSearchArmijo.Run(x, new[] { -1.0 }, new[] { 1.0 }, Quad, shrink: 1.0));
    }

    [Fact]
    public void Run_AcceptedFlagFalse_WhenBacktracksExhausted()
    {
        // Pathological: descent direction but objective explodes — give 0 backtracks allowed.
        var x = new[] { 1.0 };
        Func<double[], double> badF = v => v[0] > 0 ? 1.0 : 1e9; // very large after step
        var r = LineSearchArmijo.Run(x, new[] { -10.0 }, new[] { 1.0 }, badF, initialStep: 1.0, maxBacktracks: 0);
        Assert.False(r.Accepted);
    }
}
