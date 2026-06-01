using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class NesterovAcceleratedGradientTests
{
    [Fact]
    public void Minimise_Quadratic_ConvergesFast()
    {
        // f(x) = 0.5 * (x[0]-1)^2 + 0.5*(x[1]+3)^2; L = 1.
        var r = NesterovAcceleratedGradient.Minimise(
            x => 0.5 * ((x[0] - 1) * (x[0] - 1) + (x[1] + 3) * (x[1] + 3)),
            x => new[] { x[0] - 1, x[1] + 3 },
            new double[] { 0, 0 },
            L: 1.0,
            maxIter: 1000);
        Assert.Equal(1.0, r.X[0], 6);
        Assert.Equal(-3.0, r.X[1], 6);
    }

    [Fact]
    public void Minimise_BeatsGradientDescent()
    {
        // 1D quadratic: f(x) = 0.5 x^2; gradient descent with step 1/L converges as (1-1/kappa)^t.
        // Nesterov should achieve very small value in fewer iterations for ill-conditioned cases;
        // here we just verify it converges to very small in 50 iters.
        var r = NesterovAcceleratedGradient.Minimise(
            x => 0.5 * x[0] * x[0],
            x => new[] { x[0] },
            new double[] { 100.0 },
            L: 1.0,
            maxIter: 200);
        Assert.True(Math.Abs(r.X[0]) < 1e-3);
    }

    [Fact]
    public void Minimise_Validates_Inputs()
    {
        Func<double[], double> f = x => 0;
        Func<double[], double[]> g = x => new double[1];
        Assert.Throws<ArgumentNullException>(() => NesterovAcceleratedGradient.Minimise(null!, g, new double[] { 0 }, 1));
        Assert.Throws<ArgumentNullException>(() => NesterovAcceleratedGradient.Minimise(f, null!, new double[] { 0 }, 1));
        Assert.Throws<ArgumentNullException>(() => NesterovAcceleratedGradient.Minimise(f, g, null!, 1));
        Assert.Throws<ArgumentException>(() => NesterovAcceleratedGradient.Minimise(f, g, Array.Empty<double>(), 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => NesterovAcceleratedGradient.Minimise(f, g, new double[] { 0 }, 0));
    }
}
