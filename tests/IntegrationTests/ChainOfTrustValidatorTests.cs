using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ChainOfTrustValidatorTests
{
    [Fact]
    public void Validate_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => ChainOfTrustValidator.Validate(null!));

    [Fact]
    public void Step_Empty_Throws() =>
        Assert.Throws<ArgumentException>(() => new TrustStep(" ", "p", "s", true));

    [Fact]
    public void Validate_Empty_Intact()
    {
        var report = ChainOfTrustValidator.Validate(Array.Empty<TrustStep>());
        Assert.True(report.TrustIntact);
        Assert.Contains("VL.cog.chainoftrust", report.Reason);
    }

    [Fact]
    public void Validate_GenesisFirst()
    {
        var report = ChainOfTrustValidator.Validate(new[]
        {
            new TrustStep("s1", "GENESIS", "sig1", true),
            new TrustStep("s2", "sig1", "sig2", true),
        });
        Assert.True(report.TrustIntact);
    }

    [Fact]
    public void Validate_NonGenesisFirst_Break()
    {
        var report = ChainOfTrustValidator.Validate(new[]
        {
            new TrustStep("s1", "wrong", "sig1", true),
        });
        Assert.False(report.TrustIntact);
        Assert.Equal("s1", report.FirstBreak);
    }

    [Fact]
    public void Validate_PrevSigMismatch_Break()
    {
        var report = ChainOfTrustValidator.Validate(new[]
        {
            new TrustStep("s1", "GENESIS", "sig1", true),
            new TrustStep("s2", "wrongPrev", "sig2", true),
        });
        Assert.Equal("s2", report.FirstBreak);
    }

    [Fact]
    public void Validate_UnsignedStep_Break()
    {
        var report = ChainOfTrustValidator.Validate(new[]
        {
            new TrustStep("s1", "GENESIS", "sig1", false),
        });
        Assert.False(report.TrustIntact);
        Assert.Equal("s1", report.FirstBreak);
    }

    [Fact]
    public void Validate_TaintedAfterBreak()
    {
        var report = ChainOfTrustValidator.Validate(new[]
        {
            new TrustStep("s1", "wrong", "sig1", true),
            new TrustStep("s2", "sig1", "sig2", true),
            new TrustStep("s3", "sig2", "sig3", true),
        });
        Assert.Equal(2, report.TaintedCount);
    }

    [Fact]
    public void Validate_ValidCount()
    {
        var report = ChainOfTrustValidator.Validate(new[]
        {
            new TrustStep("s1", "GENESIS", "sig1", true),
            new TrustStep("s2", "sig1", "sig2", true),
        });
        Assert.Equal(2, report.ValidCount);
    }

    [Fact]
    public void Validate_FirstStepNotTainted()
    {
        var report = ChainOfTrustValidator.Validate(new[]
        {
            new TrustStep("s1", "wrong", "sig1", true),
            new TrustStep("s2", "sig1", "sig2", true),
        });
        Assert.False(report.Rows[0].Tainted);
        Assert.True(report.Rows[1].Tainted);
    }
}
