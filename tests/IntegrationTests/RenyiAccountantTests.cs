using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class RenyiAccountantTests
{
    [Fact]
    public void Account_SingleStep_NoSubsampling_FormulaMatches()
    {
        // alpha / (2 sigma^2) for one step, sigma=1, alpha=2 -> 1.
        var r = RenyiAccountant.Account(new[] { new RdpStep(Sigma: 1, SubsamplingDenominator: 1) }, alpha: 2, delta: 1e-5);
        Assert.Equal(1.0, r.TotalRdp, 9);
    }

    [Fact]
    public void Account_Composition_AddsAcrossSteps()
    {
        var r = RenyiAccountant.Account(new[]
        {
            new RdpStep(1, 1), new RdpStep(1, 1), new RdpStep(1, 1),
        }, alpha: 2, delta: 1e-5);
        Assert.Equal(3.0, r.TotalRdp, 9);
    }

    [Fact]
    public void Account_Subsampling_ReducesRdp()
    {
        var full = RenyiAccountant.Account(new[] { new RdpStep(1, 1) }, 2, 1e-5);
        var sub = RenyiAccountant.Account(new[] { new RdpStep(1, 100) }, 2, 1e-5);
        Assert.True(sub.TotalRdp < full.TotalRdp);
    }

    [Fact]
    public void Account_LargerSigma_ReducesRdp()
    {
        var s1 = RenyiAccountant.Account(new[] { new RdpStep(1, 1) }, 2, 1e-5);
        var s2 = RenyiAccountant.Account(new[] { new RdpStep(2, 1) }, 2, 1e-5);
        Assert.True(s2.TotalRdp < s1.TotalRdp);
    }

    [Fact]
    public void Account_EpsilonContainsLogTerm()
    {
        // eps = total + log(1/delta) / (alpha-1)
        var r = RenyiAccountant.Account(new[] { new RdpStep(1, 1) }, alpha: 2, delta: Math.Exp(-1));
        Assert.Equal(1.0 + 1.0, r.EpsilonAtDelta, 9);
    }

    [Fact]
    public void Account_AlphaAtMostOne_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            RenyiAccountant.Account(new[] { new RdpStep(1, 1) }, 1.0, 1e-5));
    }

    [Fact]
    public void Account_DeltaOutOfRange_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            RenyiAccountant.Account(new[] { new RdpStep(1, 1) }, 2, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            RenyiAccountant.Account(new[] { new RdpStep(1, 1) }, 2, 1));
    }

    [Fact]
    public void Account_NonPositiveSigma_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            RenyiAccountant.Account(new[] { new RdpStep(0, 1) }, 2, 1e-5));
    }

    [Fact]
    public void Account_EmptySteps_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            RenyiAccountant.Account(Array.Empty<RdpStep>(), 2, 1e-5));
    }

    [Fact]
    public void Account_ReasonContainsNamespace()
    {
        var r = RenyiAccountant.Account(new[] { new RdpStep(1, 1) }, 2, 1e-5);
        Assert.Contains("VL.cog.rdp", r.Reason);
    }
}
