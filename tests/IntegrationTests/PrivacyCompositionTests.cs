using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class PrivacyCompositionTests
{
    [Fact]
    public void Compose_BasicTighter_ForLargeEps()
    {
        // Large eps: basic linear sum is tighter than advanced.
        var r = PrivacyComposition.Compose(epsilon: 2.0, delta: 0, k: 2, deltaPrime: 1e-5);
        Assert.Equal("basic", r.Regime);
        Assert.Equal(4.0, r.TotalEpsilon, 9);
    }

    [Fact]
    public void Compose_AdvancedTighter_ForSmallEpsManyRepeats()
    {
        // Many repeats with small eps -> advanced sqrt(k) scaling beats linear k.
        var r = PrivacyComposition.Compose(epsilon: 0.1, delta: 0, k: 1000, deltaPrime: 1e-5);
        Assert.Equal("advanced", r.Regime);
        Assert.True(r.TotalEpsilon < 1000 * 0.1);
    }

    [Fact]
    public void Compose_DeltaAccumulates()
    {
        var r = PrivacyComposition.Compose(epsilon: 1.0, delta: 1e-6, k: 5, deltaPrime: 1e-5);
        // basic regime: total delta = k*delta = 5e-6.
        Assert.Equal(5e-6, r.TotalDelta, 12);
    }

    [Fact]
    public void Compose_Validates_Inputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PrivacyComposition.Compose(0, 0, 1, 1e-5));
        Assert.Throws<ArgumentOutOfRangeException>(() => PrivacyComposition.Compose(1, 1, 1, 1e-5));
        Assert.Throws<ArgumentOutOfRangeException>(() => PrivacyComposition.Compose(1, 0, 0, 1e-5));
        Assert.Throws<ArgumentOutOfRangeException>(() => PrivacyComposition.Compose(1, 0, 1, 0));
    }
}
