using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class BottleneckLocatorTests
{
    private static List<PipelineStage> Pipeline() => new()
    {
        new PipelineStage("ingest", capacity: 100, load: 50),
        new PipelineStage("render", capacity: 30, load: 25),
        new PipelineStage("encode", capacity: 80, load: 60),
    };

    [Fact]
    public void Locate_FindsMinCapacityStage()
    {
        var r = BottleneckLocator.Locate(Pipeline());
        Assert.Equal("render", r.BottleneckName);
        Assert.Equal(30, r.BottleneckCapacity, 6);
    }

    [Fact]
    public void Locate_ThroughputEqualsBottleneckCapacity()
    {
        var r = BottleneckLocator.Locate(Pipeline());
        Assert.Equal(30, r.Throughput, 6);
    }

    [Fact]
    public void Locate_ComputesUtilisation()
    {
        var r = BottleneckLocator.Locate(Pipeline());
        Assert.Equal(25.0 / 30.0, r.BottleneckUtilisation, 6);
        Assert.Equal(0.5, r.Rows[0].Utilisation, 6);
    }

    [Fact]
    public void Locate_FlagsOverloadedStages()
    {
        var stages = new[]
        {
            new PipelineStage("a", 10, 15),
            new PipelineStage("b", 50, 20),
            new PipelineStage("c", 5, 6),
        };
        var r = BottleneckLocator.Locate(stages);
        Assert.Equal(2, r.OverloadedCount);
        Assert.True(r.Rows[0].Overloaded);
        Assert.False(r.Rows[1].Overloaded);
        Assert.True(r.Rows[2].Overloaded);
    }

    [Fact]
    public void Locate_RowsPreserveInputOrder()
    {
        var r = BottleneckLocator.Locate(Pipeline());
        Assert.Equal(new[] { "ingest", "render", "encode" }, r.Rows.Select(x => x.Name));
    }

    [Fact]
    public void Locate_StageCountIsSet()
    {
        var r = BottleneckLocator.Locate(Pipeline());
        Assert.Equal(3, r.StageCount);
    }

    [Fact]
    public void Locate_ReasonContainsNamespace()
    {
        var r = BottleneckLocator.Locate(Pipeline());
        Assert.Contains("VL.cog.bottleneck", r.Reason);
    }

    [Fact]
    public void Locate_RejectsEmpty()
    {
        Assert.Throws<ArgumentException>(() => BottleneckLocator.Locate(Array.Empty<PipelineStage>()));
    }

    [Fact]
    public void PipelineStage_RejectsNonPositiveCapacity()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PipelineStage("x", 0, 5));
    }

    [Fact]
    public void PipelineStage_RejectsNegativeLoad()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PipelineStage("x", 10, -1));
    }
}
