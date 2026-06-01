using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class BlameAssignerTests
{
    [Fact]
    public void Null_throws()
        => Assert.Throws<ArgumentNullException>(() => BlameAssigner.Assign(null!));

    [Fact]
    public void Bad_decay_throws()
        => Assert.Throws<ArgumentOutOfRangeException>(
            () => BlameAssigner.Assign(Array.Empty<BlameCandidate>(), decay: 1.5));

    [Fact]
    public void Out_of_range_prior_throws()
        => Assert.Throws<ArgumentOutOfRangeException>(
            () => new BlameCandidate("x", 1.5, 0.5));

    [Fact]
    public void Empty_yields_empty_report()
    {
        var r = BlameAssigner.Assign(Array.Empty<BlameCandidate>());
        Assert.Empty(r.Assignments);
        Assert.Equal(string.Empty, r.PrimaryBlame);
        Assert.Equal(0, r.PrimaryConfidence);
    }

    [Fact]
    public void Posteriors_sum_to_one()
    {
        var r = BlameAssigner.Assign(new[]
        {
            new BlameCandidate("a", 0.5, 0.5),
            new BlameCandidate("b", 0.2, 0.4),
            new BlameCandidate("c", 0.1, 0.1),
        });
        var sum = 0.0;
        foreach (var a in r.Assignments) sum += a.Posterior;
        Assert.Equal(1.0, sum, 6);
    }

    [Fact]
    public void Pure_prior_when_decay_zero()
    {
        // Recency irrelevant; primary should be the highest prior.
        var r = BlameAssigner.Assign(new[]
        {
            new BlameCandidate("low",  0.1, 1.0),
            new BlameCandidate("high", 0.9, 0.0),
        }, decay: 0.0);
        Assert.Equal("high", r.PrimaryBlame);
    }

    [Fact]
    public void Pure_recency_when_decay_one()
    {
        // Prior irrelevant; primary should be the highest recency.
        var r = BlameAssigner.Assign(new[]
        {
            new BlameCandidate("old",   0.9, 0.1),
            new BlameCandidate("fresh", 0.1, 0.9),
        }, decay: 1.0);
        Assert.Equal("fresh", r.PrimaryBlame);
    }

    [Fact]
    public void Reason_carries_namespace()
    {
        var r = BlameAssigner.Assign(new[] { new BlameCandidate("x", 0.5, 0.5) });
        Assert.Contains("VL.cog.blame", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var input = new[]
        {
            new BlameCandidate("a", 0.4, 0.5),
            new BlameCandidate("b", 0.6, 0.3),
        };
        var a = BlameAssigner.Assign(input, 0.5);
        var b = BlameAssigner.Assign(input, 0.5);
        Assert.Equal(a.PrimaryBlame, b.PrimaryBlame);
        Assert.Equal(a.PrimaryConfidence, b.PrimaryConfidence);
    }
}
