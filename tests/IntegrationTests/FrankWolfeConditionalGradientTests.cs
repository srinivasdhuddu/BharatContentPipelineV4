using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class FrankWolfeConditionalGradientTests
{
    [Fact]
    public void Solve_LinearObjective_ConvergesToVertex()
    {
        // min <c, x> over simplex with c = [1, -2, 3]; optimum is e_1 (coordinate 1).
        var c = new double[] { 1, -2, 3 };
        var r = FrankWolfeConditionalGradient.Solve(
            x => { double s = 0; for (int i = 0; i < 3; i++) s += c[i] * x[i]; return s; },
            x => c,
            dim: 3, maxIter: 500);
        Assert.True(r.X[1] > 0.99);
        Assert.True(r.X[0] < 0.01);
        Assert.True(r.X[2] < 0.01);
    }

    [Fact]
    public void Solve_QuadraticOnSimplex_FindsCenter()
    {
        // min sum x_i^2 subject to simplex; optimum = uniform 1/n with value 1/n.
        int n = 4;
        var r = FrankWolfeConditionalGradient.Solve(
            x => { double s = 0; for (int i = 0; i < n; i++) s += x[i] * x[i]; return s; },
            x => { var g = new double[n]; for (int i = 0; i < n; i++) g[i] = 2 * x[i]; return g; },
            dim: n, maxIter: 2000, tol: 1e-8);
        for (int i = 0; i < n; i++) Assert.Equal(1.0 / n, r.X[i], 2);
    }

    [Fact]
    public void Solve_Validates_Inputs()
    {
        Func<double[], double> f = x => 0;
        Func<double[], double[]> g = x => new double[1];
        Assert.Throws<ArgumentNullException>(() => FrankWolfeConditionalGradient.Solve(null!, g, 1));
        Assert.Throws<ArgumentNullException>(() => FrankWolfeConditionalGradient.Solve(f, null!, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => FrankWolfeConditionalGradient.Solve(f, g, 0));
    }
}
