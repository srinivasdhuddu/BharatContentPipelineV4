using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class GroverSearchSimulatorTests
{
    [Fact]
    public void Optimal_Grover_HighProbability()
    {
        var r = GroverSearchSimulator.Run(nQubits: 6, markedIndex: 17);
        Assert.True(r.MarkedProbability > 0.9, $"P={r.MarkedProbability}");
    }

    [Fact]
    public void Zero_Iterations_GivesUniformProbability()
    {
        var r = GroverSearchSimulator.Run(nQubits: 3, markedIndex: 5, iterations: 0);
        Assert.Equal(1.0 / 8, r.MarkedProbability, 9);
    }

    [Fact]
    public void Validates_Input()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => GroverSearchSimulator.Run(0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => GroverSearchSimulator.Run(2, 99));
    }
}
