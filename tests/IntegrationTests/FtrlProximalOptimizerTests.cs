using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class FtrlProximalOptimizerTests
{
    [Fact]
    public void Run_NoGradients_KeepsZeroWeights()
    {
        var r = FtrlProximalOptimizer.Run(3, Array.Empty<double[]>());
        Assert.Equal(new[] { 0.0, 0.0, 0.0 }, r.Weights);
    }

    [Fact]
    public void Run_StrongL1_ProducesSparseSolution()
    {
        // Constant gradient on dim 0 only; dim 1 gets zero gradient.
        var grads = new List<double[]>();
        for (int t = 0; t < 50; t++) grads.Add(new[] { 0.1, 0.0 });
        var r = FtrlProximalOptimizer.Run(2, grads, alpha: 0.5, lambda1: 0.1);
        // Dim 1 has zero z so weight stays 0; dim 0 should be non-zero negative (descend).
        Assert.Equal(0.0, r.Weights[1]);
        Assert.True(r.Weights[0] < 0);
    }

    [Fact]
    public void Run_ZeroL1_AllowsAnyMagnitude()
    {
        var grads = new List<double[]>();
        for (int t = 0; t < 20; t++) grads.Add(new[] { 1.0 });
        var r = FtrlProximalOptimizer.Run(1, grads, alpha: 1.0);
        Assert.NotEqual(0.0, r.Weights[0]);
    }

    [Fact]
    public void Run_Validates_Inputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            FtrlProximalOptimizer.Run(0, Array.Empty<double[]>()));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            FtrlProximalOptimizer.Run(2, Array.Empty<double[]>(), alpha: -0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            FtrlProximalOptimizer.Run(2, Array.Empty<double[]>(), lambda1: -0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            FtrlProximalOptimizer.Run(2, Array.Empty<double[]>(), lambda2: -0.1));
        Assert.Throws<ArgumentException>(() =>
            FtrlProximalOptimizer.Run(2, new[] { new[] { 1.0 } }));
    }

    [Fact]
    public void Run_L2Regularization_ShrinksWeight()
    {
        var grads = new List<double[]>();
        for (int t = 0; t < 30; t++) grads.Add(new[] { 0.5 });
        var noL2 = FtrlProximalOptimizer.Run(1, grads, alpha: 1.0);
        var withL2 = FtrlProximalOptimizer.Run(1, grads, alpha: 1.0, lambda2: 5.0);
        Assert.True(Math.Abs(withL2.Weights[0]) < Math.Abs(noL2.Weights[0]));
    }
}
