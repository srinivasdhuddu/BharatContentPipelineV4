using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class PlaybookExtractorTests
{
    [Fact]
    public void Extract_NullIncidents_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => PlaybookExtractor.Extract(null!));
    }

    [Fact]
    public void Extract_Empty_Yields_Zero()
    {
        var report = PlaybookExtractor.Extract(Array.Empty<ResolvedIncident>());
        Assert.Empty(report.Playbooks);
        Assert.Contains("VL.cog.playbook", report.Reason);
    }

    [Fact]
    public void Extract_SinglePerSymptom_Confidence_1()
    {
        var inc = new[]
        {
            new ResolvedIncident("Crash", new[] { "Restart", "Verify" }),
        };
        var report = PlaybookExtractor.Extract(inc);
        Assert.Single(report.Playbooks);
        Assert.Equal(1.0, report.Playbooks[0].Confidence);
        Assert.Equal(new[] { "Restart", "Verify" }, report.Playbooks[0].CanonicalFix.ToArray());
    }

    [Fact]
    public void Extract_PicksMostCommonSequence()
    {
        var inc = new[]
        {
            new ResolvedIncident("Crash", new[] { "A", "B" }),
            new ResolvedIncident("Crash", new[] { "A", "B" }),
            new ResolvedIncident("Crash", new[] { "X", "Y" }),
        };
        var report = PlaybookExtractor.Extract(inc);
        var crash = report.Playbooks.Single(p => p.Symptom == "Crash");
        Assert.Equal(new[] { "A", "B" }, crash.CanonicalFix.ToArray());
        Assert.Equal(2, crash.Occurrences);
        Assert.Equal(3, crash.Total);
        Assert.InRange(crash.Confidence, 0.66, 0.67);
    }

    [Fact]
    public void Extract_GroupsBySymptom()
    {
        var inc = new[]
        {
            new ResolvedIncident("Crash", new[] { "A" }),
            new ResolvedIncident("Slow", new[] { "B" }),
        };
        var report = PlaybookExtractor.Extract(inc);
        Assert.Equal(2, report.SymptomCount);
    }

    [Fact]
    public void Extract_OrdersByConfidenceDesc()
    {
        var inc = new[]
        {
            new ResolvedIncident("S1", new[] { "A" }),
            new ResolvedIncident("S1", new[] { "B" }),
            new ResolvedIncident("S2", new[] { "X" }),
        };
        var report = PlaybookExtractor.Extract(inc);
        Assert.Equal("S2", report.Playbooks[0].Symptom);
        Assert.Equal(1.0, report.Playbooks[0].Confidence);
    }

    [Fact]
    public void Extract_HandlesEmptyFixSteps()
    {
        var inc = new[]
        {
            new ResolvedIncident("X", Array.Empty<string>()),
            new ResolvedIncident("X", Array.Empty<string>()),
        };
        var report = PlaybookExtractor.Extract(inc);
        Assert.Single(report.Playbooks);
        Assert.Empty(report.Playbooks[0].CanonicalFix);
    }

    [Fact]
    public void Extract_NamespaceInReason()
    {
        var report = PlaybookExtractor.Extract(Array.Empty<ResolvedIncident>());
        Assert.Contains("VL.cog.playbook", report.Reason);
    }

    [Fact]
    public void Extract_Deterministic()
    {
        var inc = new[]
        {
            new ResolvedIncident("S", new[] { "A", "B" }),
            new ResolvedIncident("S", new[] { "A", "B" }),
        };
        var a = PlaybookExtractor.Extract(inc);
        var b = PlaybookExtractor.Extract(inc);
        Assert.Equal(a.Playbooks.Select(p => p.Symptom), b.Playbooks.Select(p => p.Symptom));
    }
}
