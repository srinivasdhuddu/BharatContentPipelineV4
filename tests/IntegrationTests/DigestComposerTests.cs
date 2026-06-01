using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class DigestComposerTests
{
    [Fact]
    public void Compose_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => DigestComposer.Compose(null!));

    [Fact]
    public void Item_InvalidSeverity_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new DigestItem("a", "h", 1.5));

    [Fact]
    public void Compose_Empty_Yields_Empty()
    {
        var report = DigestComposer.Compose(Array.Empty<DigestItem>());
        Assert.Empty(report.Sections);
        Assert.Equal(0.0, report.OverallMaxSeverity);
        Assert.Contains("VL.cog.digest", report.Reason);
    }

    [Fact]
    public void Compose_GroupsByAxis()
    {
        var items = new[]
        {
            new DigestItem("cost", "h1", 0.3),
            new DigestItem("cost", "h2", 0.5),
            new DigestItem("resilience", "h3", 0.7),
        };
        var report = DigestComposer.Compose(items);
        Assert.Equal(2, report.SectionCount);
        Assert.Equal(3, report.TotalItems);
    }

    [Fact]
    public void Compose_OrdersByMaxSeverityDesc()
    {
        var items = new[]
        {
            new DigestItem("a", "lo", 0.1),
            new DigestItem("b", "hi", 0.9),
        };
        var report = DigestComposer.Compose(items);
        Assert.Equal("b", report.Sections[0].Axis);
        Assert.Equal(0.9, report.OverallMaxSeverity);
    }

    [Fact]
    public void Compose_ItemsWithinSection_OrderedBySeverityDesc()
    {
        var items = new[]
        {
            new DigestItem("x", "low", 0.1),
            new DigestItem("x", "high", 0.9),
        };
        var report = DigestComposer.Compose(items);
        Assert.Equal("high", report.Sections[0].Items[0].Headline);
    }

    [Fact]
    public void Compose_PerSectionMaxSeverity()
    {
        var items = new[]
        {
            new DigestItem("a", "h1", 0.2),
            new DigestItem("a", "h2", 0.6),
        };
        var report = DigestComposer.Compose(items);
        Assert.Equal(0.6, report.Sections[0].MaxSeverity);
    }

    [Fact]
    public void Compose_TieAxis_OrderedByName()
    {
        var items = new[]
        {
            new DigestItem("zebra", "h", 0.5),
            new DigestItem("alpha", "h", 0.5),
        };
        var report = DigestComposer.Compose(items);
        Assert.Equal("alpha", report.Sections[0].Axis);
    }

    [Fact]
    public void Compose_Deterministic()
    {
        var items = new[]
        {
            new DigestItem("a", "h", 0.5),
            new DigestItem("b", "h", 0.6),
        };
        var a = DigestComposer.Compose(items);
        var b = DigestComposer.Compose(items);
        Assert.Equal(a.Sections.Select(s => s.Axis), b.Sections.Select(s => s.Axis));
    }
}
