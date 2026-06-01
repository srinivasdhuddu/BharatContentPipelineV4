using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ScalingProjectorTests
{
    private static List<ScalingDemandPoint> Demand() => new()
    {
        new ScalingDemandPoint("00:00", 100),
        new ScalingDemandPoint("06:00", 250),
        new ScalingDemandPoint("12:00", 500),
        new ScalingDemandPoint("18:00", 300),
    };

    [Fact]
    public void Project_CeilsRequiredReplicas()
    {
        var r = ScalingProjector.Project(Demand(), perReplicaQps: 100);
        Assert.Equal(1, r.Rows[0].RequiredReplicas);
        Assert.Equal(3, r.Rows[1].RequiredReplicas);
        Assert.Equal(5, r.Rows[2].RequiredReplicas);
        Assert.Equal(3, r.Rows[3].RequiredReplicas);
    }

    [Fact]
    public void Project_AppliesSafetyFactor()
    {
        var r = ScalingProjector.Project(
            new[] { new ScalingDemandPoint("w", 100) },
            perReplicaQps: 100,
            safetyFactor: 1.5);
        Assert.Equal(2, r.Rows[0].RequiredReplicas);
    }

    [Fact]
    public void Project_HonoursMinReplicas()
    {
        var r = ScalingProjector.Project(
            new[] { new ScalingDemandPoint("w", 0) },
            perReplicaQps: 100,
            minReplicas: 2);
        Assert.Equal(2, r.Rows[0].RequiredReplicas);
    }

    [Fact]
    public void Project_HeadroomIsReplicasTimesPerReplicaMinusQps()
    {
        var r = ScalingProjector.Project(
            new[] { new ScalingDemandPoint("w", 250) },
            perReplicaQps: 100);
        Assert.Equal(3, r.Rows[0].RequiredReplicas);
        Assert.Equal(50, r.Rows[0].Headroom, 6);
    }

    [Fact]
    public void Project_PeakAndMinAreSet()
    {
        var r = ScalingProjector.Project(Demand(), perReplicaQps: 100);
        Assert.Equal(5, r.PeakReplicas);
        Assert.Equal(1, r.MinReplicas);
    }

    [Fact]
    public void Project_MeanReplicasIsAverage()
    {
        var r = ScalingProjector.Project(Demand(), perReplicaQps: 100);
        Assert.Equal((1 + 3 + 5 + 3) / 4.0, r.MeanReplicas, 6);
    }

    [Fact]
    public void Project_ReasonContainsNamespace()
    {
        var r = ScalingProjector.Project(Demand(), perReplicaQps: 100);
        Assert.Contains("VL.cog.scaling", r.Reason);
    }

    [Fact]
    public void Project_RejectsNonPositivePerReplica()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ScalingProjector.Project(Demand(), perReplicaQps: 0));
    }

    [Fact]
    public void Project_RejectsSafetyFactorBelowOne()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ScalingProjector.Project(Demand(), perReplicaQps: 100, safetyFactor: 0.9));
    }

    [Fact]
    public void Project_RejectsEmpty()
    {
        Assert.Throws<ArgumentException>(() =>
            ScalingProjector.Project(Array.Empty<ScalingDemandPoint>(), perReplicaQps: 100));
    }
}
