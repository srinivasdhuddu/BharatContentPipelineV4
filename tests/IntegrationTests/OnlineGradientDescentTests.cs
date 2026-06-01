using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class OnlineGradientDescentTests
{
    [Fact]
    public void Run_ConstantGradient_StepsAwayFromGradient()
    {
        // f_t(w) = <g, w>, g = (1,0). OGD should move toward -x axis up to projection.
        var grads = new List<double[]>();
        for (int t = 0; t < 200; t++) grads.Add(new[] { 1.0, 0.0 });
        var r = OnlineGradientDescent.Run(2, grads, radius: 1.0, gradientBound: 1.0);
        // Should sit at boundary near (-1, 0).
        Assert.True(r.Weights[0] < -0.9, $"got {r.Weights[0]}");
        Assert.Equal(0.0, r.Weights[1], 6);
        // L2 norm <= R.
        double n2 = r.Weights[0] * r.Weights[0] + r.Weights[1] * r.Weights[1];
        Assert.True(n2 <= 1.0 + 1e-9);
    }

    [Fact]
    public void Run_Projection_KeepsInsideBall()
    {
        // Large gradients quickly push beyond ball; projection must clamp.
        var grads = new List<double[]>();
        for (int t = 0; t < 50; t++) grads.Add(new[] { 100.0 });
        var r = OnlineGradientDescent.Run(1, grads, radius: 0.5, gradientBound: 100.0);
        Assert.True(Math.Abs(r.Weights[0]) <= 0.5 + 1e-9);
    }

    [Fact]
    public void Run_LearningRateDecays()
    {
        var grads = new List<double[]>();
        for (int t = 0; t < 100; t++) grads.Add(new[] { 0.0 });
        var r = OnlineGradientDescent.Run(1, grads, radius: 1.0, gradientBound: 1.0);
        // Final eta = R / (G * sqrt(T)) = 1 / sqrt(100) = 0.1
        Assert.Equal(0.1, r.FinalLearningRate, 9);
    }

    [Fact]
    public void Run_NoUpdates_StaysAtZero()
    {
        var r = OnlineGradientDescent.Run(3, Array.Empty<double[]>(), 1.0, 1.0);
        Assert.Equal(new[] { 0.0, 0.0, 0.0 }, r.Weights);
    }

    [Fact]
    public void Run_Validates_Inputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            OnlineGradientDescent.Run(0, Array.Empty<double[]>(), 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            OnlineGradientDescent.Run(2, Array.Empty<double[]>(), 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            OnlineGradientDescent.Run(2, Array.Empty<double[]>(), 1, 0));
        Assert.Throws<ArgumentException>(() =>
            OnlineGradientDescent.Run(2, new[] { new[] { 1.0 } }, 1, 1));
    }
}
