using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class MarkovChainStationaryTests
{
    [Fact]
    public void Solve_DoublyStochastic_UniformStationary()
    {
        // P symmetric doubly-stochastic -> uniform stationary distribution.
        var P = new double[3, 3] { { 0.5, 0.25, 0.25 }, { 0.25, 0.5, 0.25 }, { 0.25, 0.25, 0.5 } };
        var r = MarkovChainStationary.Solve(P);
        Assert.Equal(1.0 / 3, r.Pi[0], 6);
        Assert.Equal(1.0 / 3, r.Pi[1], 6);
        Assert.Equal(1.0 / 3, r.Pi[2], 6);
    }

    [Fact]
    public void Solve_TwoStateChain_KnownStationary()
    {
        // P = [[0.7, 0.3],[0.4, 0.6]]; stationary pi proportional to (0.4, 0.3) -> (4/7, 3/7).
        var P = new double[2, 2] { { 0.7, 0.3 }, { 0.4, 0.6 } };
        var r = MarkovChainStationary.Solve(P);
        Assert.Equal(4.0 / 7, r.Pi[0], 6);
        Assert.Equal(3.0 / 7, r.Pi[1], 6);
        Assert.Equal(1.0, r.Pi[0] + r.Pi[1], 9);
    }

    [Fact]
    public void Solve_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => MarkovChainStationary.Solve(null!));
        Assert.Throws<ArgumentException>(() => MarkovChainStationary.Solve(new double[2, 3]));
        Assert.Throws<ArgumentException>(() => MarkovChainStationary.Solve(new double[2, 2] { { 0.5, 0.4 }, { 0.5, 0.5 } }));
        Assert.Throws<ArgumentOutOfRangeException>(() => MarkovChainStationary.Solve(new double[1, 1] { { 1 } }, maxIter: 0));
    }
}
