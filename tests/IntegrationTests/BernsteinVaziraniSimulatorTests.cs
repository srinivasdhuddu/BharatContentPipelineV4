using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class BernsteinVaziraniSimulatorTests
{
    [Theory]
    [InlineData(3, 5)]
    [InlineData(4, 11)]
    [InlineData(5, 23)]
    public void RecoversHidden_Deterministically(int n, int s)
    {
        var r = BernsteinVaziraniSimulator.Run(n, s);
        Assert.Equal(s, r.RecoveredHidden);
        Assert.True(r.Match);
    }

    [Fact]
    public void Validates_Input()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BernsteinVaziraniSimulator.Run(0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => BernsteinVaziraniSimulator.Run(2, 99));
    }
}
