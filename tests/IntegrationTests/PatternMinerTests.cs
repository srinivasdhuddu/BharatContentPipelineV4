using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class PatternMinerTests
{
    [Fact]
    public void Mine_NullSequences_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => PatternMiner.Mine(null!));
    }

    [Fact]
    public void Policy_InvalidWindow_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MiningPolicy(WindowSize: 0));
    }

    [Fact]
    public void Policy_InvalidSupport_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MiningPolicy(MinSupport: 0));
    }

    [Fact]
    public void Mine_Empty_Yields_Zero()
    {
        var report = PatternMiner.Mine(Array.Empty<IncidentSequence>());
        Assert.Empty(report.Patterns);
        Assert.Equal(0, report.PatternCount);
        Assert.Contains("VL.cog.pattern", report.Reason);
    }

    [Fact]
    public void Mine_Bigrams_CountsCorrectly()
    {
        var seqs = new IncidentSequence[]
        {
            new("I1", new[] { "A", "B", "C" }),
            new("I2", new[] { "A", "B", "D" }),
            new("I3", new[] { "X", "Y" }),
        };
        var report = PatternMiner.Mine(seqs, new MiningPolicy(WindowSize: 2, MinSupport: 2));
        Assert.Single(report.Patterns);
        Assert.Equal("A > B", report.Patterns[0].Key);
        Assert.Equal(2, report.Patterns[0].Count);
    }

    [Fact]
    public void Mine_OrdersByCountDescThenKey()
    {
        var seqs = new IncidentSequence[]
        {
            new("I1", new[] { "Z", "Y" }),
            new("I2", new[] { "Z", "Y" }),
            new("I3", new[] { "Z", "Y" }),
            new("I4", new[] { "A", "B" }),
            new("I5", new[] { "A", "B" }),
        };
        var report = PatternMiner.Mine(seqs, new MiningPolicy(WindowSize: 2, MinSupport: 2));
        Assert.Equal("Z > Y", report.Patterns[0].Key);
        Assert.Equal(3, report.Patterns[0].Count);
        Assert.Equal("A > B", report.Patterns[1].Key);
        Assert.Equal(2, report.Patterns[1].Count);
    }

    [Fact]
    public void Mine_BelowSupport_Excluded()
    {
        var seqs = new IncidentSequence[]
        {
            new("I1", new[] { "A", "B" }),
        };
        var report = PatternMiner.Mine(seqs, new MiningPolicy(WindowSize: 2, MinSupport: 2));
        Assert.Empty(report.Patterns);
    }

    [Fact]
    public void Mine_ShortSequence_Skipped()
    {
        var seqs = new IncidentSequence[]
        {
            new("I1", new[] { "A" }),
            new("I2", new[] { "A", "B" }),
            new("I3", new[] { "A", "B" }),
        };
        var report = PatternMiner.Mine(seqs, new MiningPolicy(WindowSize: 2, MinSupport: 2));
        Assert.Single(report.Patterns);
    }

    [Fact]
    public void Mine_Deterministic()
    {
        var seqs = new IncidentSequence[]
        {
            new("I1", new[] { "A", "B", "C" }),
            new("I2", new[] { "A", "B", "C" }),
        };
        var a = PatternMiner.Mine(seqs);
        var b = PatternMiner.Mine(seqs);
        Assert.Equal(a.Patterns.Select(p => p.Key), b.Patterns.Select(p => p.Key));
    }
}
