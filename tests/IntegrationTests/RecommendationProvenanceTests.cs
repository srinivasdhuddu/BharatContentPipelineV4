using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class RecommendationProvenanceTests
{
    [Fact]
    public void Null_throws()
        => Assert.Throws<ArgumentNullException>(() => RecommendationProvenance.Explain(null!));

    [Fact]
    public void Empty_yields_empty_report()
    {
        var r = RecommendationProvenance.Explain(Array.Empty<ProvenanceSignal>());
        Assert.Empty(r.RankedContributions);
        Assert.Equal(string.Empty, r.DominantSignal);
        Assert.Equal(0, r.TotalAbsContribution);
    }

    [Fact]
    public void Ranks_by_absolute_contribution()
    {
        var r = RecommendationProvenance.Explain(new[]
        {
            new ProvenanceSignal("a", 1.0, 0.5),  // |0.5|
            new ProvenanceSignal("b", -2.0, 1.0), // |2.0| -> dominant
            new ProvenanceSignal("c", 0.5, 1.0),  // |0.5|
        });
        Assert.Equal("b", r.DominantSignal);
        Assert.Equal(3, r.RankedContributions.Count);
        Assert.Equal("b", r.RankedContributions[0].Name);
    }

    [Fact]
    public void Share_pct_sums_to_100()
    {
        var r = RecommendationProvenance.Explain(new[]
        {
            new ProvenanceSignal("a", 1.0, 1.0),
            new ProvenanceSignal("b", 1.0, 1.0),
        });
        var total = 0.0;
        foreach (var c in r.RankedContributions) total += c.SharePct;
        Assert.Equal(100.0, total, 6);
    }

    [Fact]
    public void All_zero_signals_yield_neutral_rationale()
    {
        var r = RecommendationProvenance.Explain(new[]
        {
            new ProvenanceSignal("a", 0, 0),
            new ProvenanceSignal("b", 1, 0),
        });
        Assert.Equal(0.0, r.TotalAbsContribution);
        Assert.Contains("neutral", r.Rationale, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Tie_broken_by_name_ordinal()
    {
        var r = RecommendationProvenance.Explain(new[]
        {
            new ProvenanceSignal("zeta",  1.0, 1.0),
            new ProvenanceSignal("alpha", 1.0, 1.0),
        });
        Assert.Equal("alpha", r.RankedContributions[0].Name);
    }

    [Fact]
    public void Reason_carries_namespace()
    {
        var r = RecommendationProvenance.Explain(new[] { new ProvenanceSignal("a", 1, 1) });
        Assert.Contains("VL.cog.provenance", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var input = new[] { new ProvenanceSignal("a", 1, 1), new ProvenanceSignal("b", 2, 1) };
        var a = RecommendationProvenance.Explain(input);
        var b = RecommendationProvenance.Explain(input);
        Assert.Equal(a.DominantSignal, b.DominantSignal);
        Assert.Equal(a.TotalAbsContribution, b.TotalAbsContribution);
    }
}
