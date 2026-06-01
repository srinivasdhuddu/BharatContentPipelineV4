using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class NewtonRootFinderTests
{
    [Fact]
    public void Find_SqrtTwo_Converges()
    {
        // f(x) = x^2 - 2, f'(x) = 2x. Root = sqrt(2).
        var r = NewtonRootFinder.Find(x => x * x - 2, x => 2 * x, 1.5);
        Assert.True(r.Converged);
        Assert.Equal(Math.Sqrt(2), r.Root, 9);
    }

    [Fact]
    public void Find_CubicRoot_Converges()
    {
        // f(x) = x^3 - 27. Root = 3.
        var r = NewtonRootFinder.Find(x => x * x * x - 27, x => 3 * x * x, 4.0);
        Assert.True(r.Converged);
        Assert.Equal(3.0, r.Root, 9);
    }

    [Fact]
    public void Find_AtRoot_ConvergesImmediately()
    {
        var r = NewtonRootFinder.Find(x => x - 5, _ => 1, 5.0);
        Assert.True(r.Converged);
        Assert.Equal(5.0, r.Root, 12);
        Assert.Equal(1, r.Iterations);
    }

    [Fact]
    public void Find_LinearFunction_ConvergesInOneStep()
    {
        // f(x) = 2x - 8, root = 4.
        var r = NewtonRootFinder.Find(x => 2 * x - 8, _ => 2, 0.0);
        Assert.True(r.Converged);
        Assert.Equal(4.0, r.Root, 12);
    }

    [Fact]
    public void Find_DerivativeZero_FlagsStalled()
    {
        // f'(x) = 0 at the start.
        var r = NewtonRootFinder.Find(x => x * x - 1, _ => 0, 0.5);
        Assert.False(r.Converged);
        Assert.Contains("stalled=True", r.Reason);
    }

    [Fact]
    public void Find_RecordsIterates()
    {
        var r = NewtonRootFinder.Find(x => x * x - 4, x => 2 * x, 3.0);
        Assert.True(r.Iterates.Count >= 2);
        Assert.Equal(3.0, r.Iterates[0], 12);
    }

    [Fact]
    public void Find_NullF_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            NewtonRootFinder.Find(null!, x => 1, 0.0));
    }

    [Fact]
    public void Find_NullDeriv_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            NewtonRootFinder.Find(x => x, null!, 0.0));
    }

    [Fact]
    public void Find_NaNGuess_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            NewtonRootFinder.Find(x => x, x => 1, double.NaN));
    }

    [Fact]
    public void Find_BadTolerance_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            NewtonRootFinder.Find(x => x, x => 1, 0.0, tolerance: 0));
    }
}
