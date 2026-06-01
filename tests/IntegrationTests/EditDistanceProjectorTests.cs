using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class EditDistanceProjectorTests
{
    [Fact]
    public void Project_KittenSitting_DistanceIsThree()
    {
        var r = EditDistanceProjector.Project("kitten", "sitting");
        Assert.Equal(3, r.Distance);
    }

    [Fact]
    public void Project_IdenticalStrings_ZeroDistance()
    {
        var r = EditDistanceProjector.Project("abc", "abc");
        Assert.Equal(0, r.Distance);
        Assert.Equal(3, r.Matches);
    }

    [Fact]
    public void Project_EmptyToTarget_AllInsertions()
    {
        var r = EditDistanceProjector.Project("", "abc");
        Assert.Equal(3, r.Distance);
        Assert.Equal(3, r.Insertions);
        Assert.Equal(0, r.Deletions);
    }

    [Fact]
    public void Project_SourceToEmpty_AllDeletions()
    {
        var r = EditDistanceProjector.Project("abc", "");
        Assert.Equal(3, r.Distance);
        Assert.Equal(3, r.Deletions);
    }

    [Fact]
    public void Project_NormalizedDistanceIsDistanceOverMaxLen()
    {
        var r = EditDistanceProjector.Project("kitten", "sitting");
        Assert.Equal(3.0 / 7.0, r.NormalizedDistance, 6);
    }

    [Fact]
    public void Project_OperationsSumToDistance()
    {
        var r = EditDistanceProjector.Project("kitten", "sitting");
        Assert.Equal(r.Distance, r.Insertions + r.Deletions + r.Substitutions);
    }

    [Fact]
    public void Project_BothEmpty_ZeroAndZeroNormalized()
    {
        var r = EditDistanceProjector.Project("", "");
        Assert.Equal(0, r.Distance);
        Assert.Equal(0, r.NormalizedDistance, 6);
    }

    [Fact]
    public void Project_ReasonContainsNamespace()
    {
        var r = EditDistanceProjector.Project("a", "b");
        Assert.Contains("VL.cog.editdist", r.Reason);
    }

    [Fact]
    public void Project_RejectsNullSource()
    {
        Assert.Throws<ArgumentNullException>(() => EditDistanceProjector.Project(null!, "x"));
    }

    [Fact]
    public void Project_OnlySubstitutions()
    {
        var r = EditDistanceProjector.Project("abc", "xyz");
        Assert.Equal(3, r.Distance);
        Assert.Equal(3, r.Substitutions);
    }
}
