using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class DerivationVerifierTests
{
    [Fact]
    public void Verify_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => DerivationVerifier.Verify(null!));

    [Fact]
    public void Step_Empty_Throws() =>
        Assert.Throws<ArgumentException>(() => new DerivationStep(" ", "h", "h"));

    [Fact]
    public void Verify_Empty_Intact()
    {
        var report = DerivationVerifier.Verify(Array.Empty<DerivationStep>());
        Assert.True(report.ChainIntact);
        Assert.Contains("VL.cog.derivation", report.Reason);
    }

    [Fact]
    public void Verify_AllMatch_Intact()
    {
        var report = DerivationVerifier.Verify(new[]
        {
            new DerivationStep("s1", "h1", "h1"),
            new DerivationStep("s2", "h2", "h2"),
        });
        Assert.True(report.ChainIntact);
        Assert.Equal(2, report.MatchCount);
        Assert.Null(report.FirstBreak);
    }

    [Fact]
    public void Verify_FirstMismatchBreak()
    {
        var report = DerivationVerifier.Verify(new[]
        {
            new DerivationStep("s1", "h1", "h1"),
            new DerivationStep("s2", "h2", "BAD"),
            new DerivationStep("s3", "h3", "h3"),
        });
        Assert.False(report.ChainIntact);
        Assert.Equal("s2", report.FirstBreak);
    }

    [Fact]
    public void Verify_TaintedAfterBreak()
    {
        var report = DerivationVerifier.Verify(new[]
        {
            new DerivationStep("s1", "h1", "BAD"),
            new DerivationStep("s2", "h2", "h2"),
            new DerivationStep("s3", "h3", "h3"),
        });
        Assert.Equal(2, report.TaintedCount);
    }

    [Fact]
    public void Verify_MismatchCount()
    {
        var report = DerivationVerifier.Verify(new[]
        {
            new DerivationStep("s1", "h1", "BAD"),
            new DerivationStep("s2", "h2", "BAD"),
        });
        Assert.Equal(2, report.MismatchCount);
    }

    [Fact]
    public void Verify_RowsMatchOrder()
    {
        var report = DerivationVerifier.Verify(new[]
        {
            new DerivationStep("a", "h", "h"),
            new DerivationStep("b", "h", "h"),
        });
        Assert.Equal("a", report.Rows[0].StepName);
        Assert.Equal("b", report.Rows[1].StepName);
    }

    [Fact]
    public void Verify_FirstStepNotTainted()
    {
        var report = DerivationVerifier.Verify(new[]
        {
            new DerivationStep("s1", "h1", "BAD"),
            new DerivationStep("s2", "h2", "h2"),
        });
        Assert.False(report.Rows[0].Tainted);
        Assert.True(report.Rows[1].Tainted);
    }

    [Fact]
    public void Verify_StepCount()
    {
        var report = DerivationVerifier.Verify(new[]
        {
            new DerivationStep("a", "h", "h"),
            new DerivationStep("b", "h", "h"),
            new DerivationStep("c", "h", "h"),
        });
        Assert.Equal(3, report.StepCount);
    }
}
