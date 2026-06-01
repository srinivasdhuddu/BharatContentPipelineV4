using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ProvenanceLedgerProjectorTests
{
    [Fact]
    public void Project_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => ProvenanceLedgerProjector.Project(null!));

    [Fact]
    public void Project_Empty_Valid()
    {
        var report = ProvenanceLedgerProjector.Project(Array.Empty<ProvenanceStep>());
        Assert.True(report.ChainValid);
        Assert.Empty(report.Entries);
        Assert.Contains("VL.cog.provenance", report.Reason);
    }

    [Fact]
    public void Project_SingleStep_LinkValid()
    {
        var steps = new[] { new ProvenanceStep("S1", "in1", "out1") };
        var report = ProvenanceLedgerProjector.Project(steps);
        Assert.True(report.ChainValid);
        Assert.True(report.Entries[0].LinkValid);
    }

    [Fact]
    public void Project_ContiguousChain_Valid()
    {
        var steps = new[]
        {
            new ProvenanceStep("S1", "h0", "h1"),
            new ProvenanceStep("S2", "h1", "h2"),
            new ProvenanceStep("S3", "h2", "h3"),
        };
        var report = ProvenanceLedgerProjector.Project(steps);
        Assert.True(report.ChainValid);
        Assert.All(report.Entries, e => Assert.True(e.LinkValid));
    }

    [Fact]
    public void Project_BrokenChain_Invalid()
    {
        var steps = new[]
        {
            new ProvenanceStep("S1", "h0", "h1"),
            new ProvenanceStep("S2", "MISMATCH", "h2"),
        };
        var report = ProvenanceLedgerProjector.Project(steps);
        Assert.False(report.ChainValid);
        Assert.False(report.Entries[1].LinkValid);
    }

    [Fact]
    public void Project_Deterministic_StableHashes()
    {
        var steps = new[]
        {
            new ProvenanceStep("S1", "a", "b"),
            new ProvenanceStep("S2", "b", "c"),
        };
        var a = ProvenanceLedgerProjector.Project(steps);
        var b = ProvenanceLedgerProjector.Project(steps);
        Assert.Equal(a.FinalChainHash, b.FinalChainHash);
        Assert.Equal(a.Entries.Select(e => e.ChainHash), b.Entries.Select(e => e.ChainHash));
    }

    [Fact]
    public void Project_HashChain_DependsOnOrder()
    {
        var s1 = new[]
        {
            new ProvenanceStep("S1", "a", "b"),
            new ProvenanceStep("S2", "b", "c"),
        };
        var s2 = new[]
        {
            new ProvenanceStep("S2", "a", "b"),
            new ProvenanceStep("S1", "b", "c"),
        };
        var r1 = ProvenanceLedgerProjector.Project(s1);
        var r2 = ProvenanceLedgerProjector.Project(s2);
        Assert.NotEqual(r1.FinalChainHash, r2.FinalChainHash);
    }

    [Fact]
    public void Project_FinalHashIsNonEmpty_WhenStepsExist()
    {
        var steps = new[] { new ProvenanceStep("S1", "a", "b") };
        var report = ProvenanceLedgerProjector.Project(steps);
        Assert.False(string.IsNullOrEmpty(report.FinalChainHash));
        Assert.Equal(16, report.FinalChainHash.Length);
    }

    [Fact]
    public void Project_StepCountMatchesEntries()
    {
        var steps = new[]
        {
            new ProvenanceStep("S1", "a", "b"),
            new ProvenanceStep("S2", "b", "c"),
            new ProvenanceStep("S3", "c", "d"),
        };
        var report = ProvenanceLedgerProjector.Project(steps);
        Assert.Equal(3, report.StepCount);
        Assert.Equal(3, report.Entries.Count);
    }
}
