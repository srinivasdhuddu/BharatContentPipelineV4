using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class BrownianMotionSamplerTests
{
    [Fact]
    public void Sample_StartsAtZero_TimesEquispaced()
    {
        var r = BrownianMotionSampler.Sample(T: 1.0, steps: 100, seed: 0);
        Assert.Equal(101, r.Times.Length);
        Assert.Equal(101, r.Values.Length);
        Assert.Equal(0.0, r.Times[0]);
        Assert.Equal(0.0, r.Values[0]);
        Assert.Equal(1.0, r.Times[100], 9);
    }

    [Fact]
    public void Sample_QuadraticVariationApproachesT()
    {
        // [W,W]_T = T a.s. With many steps the realised quadratic variation should approach T.
        var r = BrownianMotionSampler.Sample(T: 1.0, steps: 5000, seed: 13);
        double qv = 0;
        for (int i = 1; i < r.Values.Length; i++) { double d = r.Values[i] - r.Values[i - 1]; qv += d * d; }
        Assert.InRange(qv, 0.85, 1.15);
    }

    [Fact]
    public void Sample_DeterministicSeed()
    {
        var a = BrownianMotionSampler.Sample(1.0, 50, seed: 100);
        var b = BrownianMotionSampler.Sample(1.0, 50, seed: 100);
        for (int i = 0; i < a.Values.Length; i++) Assert.Equal(a.Values[i], b.Values[i], 12);
    }

    [Fact]
    public void Sample_Validates_Inputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BrownianMotionSampler.Sample(0, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => BrownianMotionSampler.Sample(1, 0));
    }
}
