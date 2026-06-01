using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class MarkovBlanketProjectorTests
{
    [Fact]
    public void Project_ClassicSprinklerNetwork_ReturnsExpectedBlanket()
    {
        // Cloudy -> Sprinkler, Cloudy -> Rain, Sprinkler -> WetGrass, Rain -> WetGrass
        // 0=Cloudy, 1=Sprinkler, 2=Rain, 3=WetGrass.
        var parents = new Dictionary<int, IReadOnlyList<int>>
        {
            [1] = new[] { 0 },
            [2] = new[] { 0 },
            [3] = new[] { 1, 2 }
        };
        var r = MarkovBlanketProjector.Project(4, parents, 1);
        // MB(Sprinkler) = parents{0} ∪ children{3} ∪ co-parents of children = {2}; so {0,2,3}.
        Assert.Equal(new[] { 0 }, r.Parents);
        Assert.Equal(new[] { 3 }, r.Children);
        Assert.Equal(new[] { 2 }, r.Coparents);
        Assert.Equal(new[] { 0, 2, 3 }, r.Blanket);
    }

    [Fact]
    public void Project_LeafNode_BlanketIsParentsOnly()
    {
        var parents = new Dictionary<int, IReadOnlyList<int>>
        {
            [2] = new[] { 0, 1 }
        };
        var r = MarkovBlanketProjector.Project(3, parents, 2);
        Assert.Equal(new[] { 0, 1 }, r.Parents);
        Assert.Empty(r.Children);
        Assert.Empty(r.Coparents);
        Assert.Equal(new[] { 0, 1 }, r.Blanket);
    }

    [Fact]
    public void Project_RootWithChildren_NoCoparents_BlanketIsChildren()
    {
        var parents = new Dictionary<int, IReadOnlyList<int>>
        {
            [1] = new[] { 0 },
            [2] = new[] { 0 }
        };
        var r = MarkovBlanketProjector.Project(3, parents, 0);
        Assert.Empty(r.Parents);
        Assert.Equal(new[] { 1, 2 }, r.Children);
        Assert.Empty(r.Coparents);
        Assert.Equal(new[] { 1, 2 }, r.Blanket);
    }

    [Fact]
    public void Project_Cycle_Throws()
    {
        var parents = new Dictionary<int, IReadOnlyList<int>>
        {
            [0] = new[] { 1 },
            [1] = new[] { 2 },
            [2] = new[] { 0 }
        };
        Assert.Throws<ArgumentException>(() => MarkovBlanketProjector.Project(3, parents, 0));
    }

    [Fact]
    public void Project_Validates_TargetRange()
    {
        var parents = new Dictionary<int, IReadOnlyList<int>>();
        Assert.Throws<ArgumentOutOfRangeException>(() => MarkovBlanketProjector.Project(3, parents, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => MarkovBlanketProjector.Project(3, parents, 3));
    }

    [Fact]
    public void Project_TargetExcludedFromBlanket()
    {
        // 0 -> 1, 0 -> 2, 1 -> 2 (so 1 is co-parent of itself for child 2; must not appear).
        var parents = new Dictionary<int, IReadOnlyList<int>>
        {
            [1] = new[] { 0 },
            [2] = new[] { 0, 1 }
        };
        var r = MarkovBlanketProjector.Project(3, parents, 1);
        Assert.DoesNotContain(1, r.Blanket);
        Assert.Equal(new[] { 0, 2 }, r.Blanket);
    }
}
