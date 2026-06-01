using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class PoissonProcessSimulatorTests
{
    [Fact]
    public void Sample_HighRate_CountCloseToExpected()
    {
        // E[N(T)] = lambda * T = 5 * 100 = 500. A single sample should be within ~10% with a deterministic seed.
        var r = PoissonProcessSimulator.Sample(lambda: 5.0, T: 100.0, seed: 42);
        Assert.InRange(r.Count, 400, 600);
    }

    [Fact]
    public void Sample_TimesAreOrderedAndInRange()
    {
        var r = PoissonProcessSimulator.Sample(lambda: 2.0, T: 10.0, seed: 7);
        for (int i = 0; i < r.EventTimes.Length; i++)
            Assert.InRange(r.EventTimes[i], 0, 10.0);
        for (int i = 1; i < r.EventTimes.Length; i++)
            Assert.True(r.EventTimes[i] > r.EventTimes[i - 1]);
    }

    [Fact]
    public void Sample_ZeroT_NoEvents()
    {
        var r = PoissonProcessSimulator.Sample(lambda: 1.0, T: 0.0, seed: 0);
        Assert.Equal(0, r.Count);
    }

    [Fact]
    public void Sample_Validates_Inputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PoissonProcessSimulator.Sample(0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => PoissonProcessSimulator.Sample(1, -1));
    }
}
