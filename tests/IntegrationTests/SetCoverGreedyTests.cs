using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class SetCoverGreedyTests
{
    [Fact]
    public void Cover_ChvatalExample_PicksLargestSetFirst()
    {
        // Universe size 6.
        // S0 = {0,1,2,3}; S1 = {0,1,4}; S2 = {2,3,5}; S3 = {4,5}
        var sets = new IReadOnlyList<int>[] {
            new[] { 0, 1, 2, 3 },
            new[] { 0, 1, 4 },
            new[] { 2, 3, 5 },
            new[] { 4, 5 }
        };
        var r = SetCoverGreedy.Cover(6, sets);
        Assert.Equal(0, r.ChosenSets[0]); // largest gain first
        Assert.Equal(6, r.CoveredCount);
    }

    [Fact]
    public void Cover_FullUniverse_AllElementsCovered()
    {
        var sets = new IReadOnlyList<int>[] {
            new[] { 0, 1 },
            new[] { 1, 2 },
            new[] { 2, 3 }
        };
        var r = SetCoverGreedy.Cover(4, sets);
        Assert.Equal(4, r.CoveredCount);
    }

    [Fact]
    public void Cover_UnreachableElement_PartialCoverage()
    {
        // Element 3 is not in any set.
        var sets = new IReadOnlyList<int>[] { new[] { 0, 1 }, new[] { 1, 2 } };
        var r = SetCoverGreedy.Cover(4, sets);
        Assert.Equal(3, r.CoveredCount);
    }

    [Fact]
    public void Cover_DegenerateEmptySets_NoSelection()
    {
        var sets = new IReadOnlyList<int>[] { Array.Empty<int>(), Array.Empty<int>() };
        var r = SetCoverGreedy.Cover(3, sets);
        Assert.Empty(r.ChosenSets);
        Assert.Equal(0, r.CoveredCount);
    }

    [Fact]
    public void Cover_Validates_ElementInUniverse()
    {
        var sets = new IReadOnlyList<int>[] { new[] { 0, 5 } };
        Assert.Throws<ArgumentOutOfRangeException>(() => SetCoverGreedy.Cover(3, sets));
    }

    [Fact]
    public void Cover_SizeBound_AtMostHnTimesOpt_OnUniformInstance()
    {
        // 4 elements, OPT = 1 (one set covers all).
        var sets = new IReadOnlyList<int>[] {
            new[] { 0, 1, 2, 3 },
            new[] { 0 }, new[] { 1 }, new[] { 2 }, new[] { 3 }
        };
        var r = SetCoverGreedy.Cover(4, sets);
        Assert.Single(r.ChosenSets);
        Assert.Equal(0, r.ChosenSets[0]);
    }
}
