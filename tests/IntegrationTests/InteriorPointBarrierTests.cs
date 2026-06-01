using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class InteriorPointBarrierTests
{
    [Fact]
    public void Solve_BoxQp_FindsInteriorOptimum()
    {
        // min 0.5*(x0-1)^2 + 0.5*(x1-2)^2 over [-5,5]^2; optimum (1,2).
        // Q = I, c = -[1,2].
        var Q = new double[2, 2] { { 1, 0 }, { 0, 1 } };
        var c = new double[] { -1, -2 };
        var lo = new double[] { -5, -5 };
        var hi = new double[] { 5, 5 };
        var r = InteriorPointBarrier.Solve(Q, c, lo, hi);
        Assert.Equal(1.0, r.X[0], 5);
        Assert.Equal(2.0, r.X[1], 5);
    }

    [Fact]
    public void Solve_BoxConstrained_OptimumOnBoundary()
    {
        // Unconstrained optimum at x=10 but box [0,3]; expect x close to 3.
        var Q = new double[1, 1] { { 1 } };
        var c = new double[] { -10 };
        var lo = new double[] { 0 };
        var hi = new double[] { 3 };
        var r = InteriorPointBarrier.Solve(Q, c, lo, hi);
        Assert.True(r.X[0] > 2.99 && r.X[0] < 3.0);
    }

    [Fact]
    public void Solve_Validates_Inputs()
    {
        var Q = new double[1, 1] { { 1 } };
        var c = new double[] { 0 };
        var lo = new double[] { 0 };
        var hi = new double[] { 1 };
        Assert.Throws<ArgumentNullException>(() => InteriorPointBarrier.Solve(null!, c, lo, hi));
        Assert.Throws<ArgumentException>(() => InteriorPointBarrier.Solve(Q, c, new double[] { 1 }, new double[] { 0 }));
        Assert.Throws<ArgumentException>(() => InteriorPointBarrier.Solve(Q, Array.Empty<double>(), Array.Empty<double>(), Array.Empty<double>()));
    }
}
