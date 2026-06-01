using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class CoherenceReportMergerTests
{
    private static CoherenceReport ReportOf(CoherenceSeverity sev)
        => new(Findings: Array.Empty<CoherenceFinding>(),
            OverallSeverity: sev,
            OkCount: 0, WarnCount: 0, CriticalCount: 0,
            Reason: "t", AppliedPolicy: CoherencePolicy.Default);

    [Fact]
    public void Null_input_throws()
        => Assert.Throws<ArgumentNullException>(() => CoherenceReportMerger.Merge(null!));

    [Fact]
    public void Empty_yields_ok_consensus_zero_agreement()
    {
        var r = CoherenceReportMerger.Merge(Array.Empty<NodeCoherenceReport>());
        Assert.Equal(0, r.NodeCount);
        Assert.Equal(CoherenceSeverity.Ok, r.ConsensusSeverity);
        Assert.Equal(0.0, r.AgreementRate);
    }

    [Fact]
    public void All_ok_yields_unanimous_ok()
    {
        var r = CoherenceReportMerger.Merge(new[]
        {
            new NodeCoherenceReport("a", ReportOf(CoherenceSeverity.Ok)),
            new NodeCoherenceReport("b", ReportOf(CoherenceSeverity.Ok)),
            new NodeCoherenceReport("c", ReportOf(CoherenceSeverity.Ok)),
        });
        Assert.Equal(CoherenceSeverity.Ok, r.ConsensusSeverity);
        Assert.Equal(3, r.OkNodeCount);
        Assert.Equal(1.0, r.AgreementRate, 6);
    }

    [Fact]
    public void Majority_critical_yields_critical_consensus()
    {
        var r = CoherenceReportMerger.Merge(new[]
        {
            new NodeCoherenceReport("a", ReportOf(CoherenceSeverity.Critical)),
            new NodeCoherenceReport("b", ReportOf(CoherenceSeverity.Critical)),
            new NodeCoherenceReport("c", ReportOf(CoherenceSeverity.Ok)),
        });
        Assert.Equal(CoherenceSeverity.Critical, r.ConsensusSeverity);
        Assert.Equal(2.0 / 3.0, r.AgreementRate, 6);
    }

    [Fact]
    public void Tie_breaks_to_max_severity()
    {
        // 1 ok, 1 warn, 1 critical → all equal → tie → Critical wins.
        var r = CoherenceReportMerger.Merge(new[]
        {
            new NodeCoherenceReport("a", ReportOf(CoherenceSeverity.Ok)),
            new NodeCoherenceReport("b", ReportOf(CoherenceSeverity.Warn)),
            new NodeCoherenceReport("c", ReportOf(CoherenceSeverity.Critical)),
        });
        Assert.Equal(CoherenceSeverity.Critical, r.ConsensusSeverity);
    }

    [Fact]
    public void Reason_carries_namespace()
    {
        var r = CoherenceReportMerger.Merge(Array.Empty<NodeCoherenceReport>());
        Assert.Contains("VL.cog.consensus", r.Reason);
    }

    [Fact]
    public void Determinism()
    {
        var input = new[]
        {
            new NodeCoherenceReport("a", ReportOf(CoherenceSeverity.Warn)),
            new NodeCoherenceReport("b", ReportOf(CoherenceSeverity.Ok)),
        };
        var a = CoherenceReportMerger.Merge(input);
        var b = CoherenceReportMerger.Merge(input);
        Assert.Equal(a.ConsensusSeverity, b.ConsensusSeverity);
        Assert.Equal(a.AgreementRate, b.AgreementRate);
    }
}
