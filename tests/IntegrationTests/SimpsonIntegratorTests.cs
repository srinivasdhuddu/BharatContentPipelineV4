using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class SimpsonIntegratorTests
{
    [Fact]
    public void Integrate_Polynomial_ExactForCubics()
    {
        // int_0^1 x^3 dx = 1/4 (Simpson is exact through cubics).
        var r = SimpsonIntegrator.Integrate(x => x * x * x, 0, 1, 2);
        Assert.Equal(0.25, r.Integral, 9);
    }

    [Fact]
    public void Integrate_Constant_ReturnsAreaOfRectangle()
    {
        var r = SimpsonIntegrator.Integrate(_ => 5.0, 0, 4, 2);
        Assert.Equal(20.0, r.Integral, 9);
    }

    [Fact]
    public void Integrate_Sine_OverFullPeriod_IsZero()
    {
        var r = SimpsonIntegrator.Integrate(Math.Sin, 0, 2 * Math.PI, 100);
        Assert.Equal(0.0, r.Integral, 9);
    }

    [Fact]
    public void Integrate_ExpAt1_MatchesEMinusOne()
    {
        var r = SimpsonIntegrator.Integrate(Math.Exp, 0, 1, 100);
        Assert.Equal(Math.E - 1, r.Integral, 6);
    }

    [Fact]
    public void Integrate_ReversedBounds_NegatesResult()
    {
        var forward = SimpsonIntegrator.Integrate(x => x * x, 0, 1, 10);
        var reversed = SimpsonIntegrator.Integrate(x => x * x, 1, 0, 10);
        Assert.Equal(-forward.Integral, reversed.Integral, 12);
    }

    [Fact]
    public void Integrate_EqualBounds_IsZero()
    {
        var r = SimpsonIntegrator.Integrate(x => x * x, 3, 3, 4);
        Assert.Equal(0.0, r.Integral);
    }

    [Fact]
    public void Integrate_OddSubdivisions_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SimpsonIntegrator.Integrate(x => x, 0, 1, 3));
    }

    [Fact]
    public void Integrate_ZeroSubdivisions_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SimpsonIntegrator.Integrate(x => x, 0, 1, 0));
    }

    [Fact]
    public void Integrate_NullF_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            SimpsonIntegrator.Integrate(null!, 0, 1, 2));
    }

    [Fact]
    public void Integrate_InfiniteBound_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            SimpsonIntegrator.Integrate(x => x, double.NegativeInfinity, 1, 2));
    }
}
