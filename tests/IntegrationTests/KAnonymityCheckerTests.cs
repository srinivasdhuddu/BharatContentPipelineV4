using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class KAnonymityCheckerTests
{
    private static IReadOnlyList<IReadOnlyList<string>> Rows(params string[][] rows)
        => rows;

    [Fact]
    public void Check_AllUniqueOnQI_FailsForKAtLeast2()
    {
        var rows = Rows(
            new[] { "30", "M" }, new[] { "31", "F" }, new[] { "32", "M" });
        var r = KAnonymityChecker.Check(rows, new[] { 0, 1 }, k: 2);
        Assert.False(r.Satisfies);
        Assert.Equal(1, r.SmallestClassSize);
    }

    [Fact]
    public void Check_GroupedByGenderOnly_PassesForK2()
    {
        var rows = Rows(
            new[] { "30", "M" }, new[] { "31", "M" }, new[] { "32", "F" }, new[] { "33", "F" });
        var r = KAnonymityChecker.Check(rows, new[] { 1 }, k: 2);
        Assert.True(r.Satisfies);
    }

    [Fact]
    public void Check_K1_AlwaysSatisfied()
    {
        var rows = Rows(new[] { "x" }, new[] { "y" });
        var r = KAnonymityChecker.Check(rows, new[] { 0 }, k: 1);
        Assert.True(r.Satisfies);
    }

    [Fact]
    public void Check_ViolatingClassesReported()
    {
        var rows = Rows(
            new[] { "M" }, new[] { "M" }, new[] { "M" }, new[] { "F" });
        var r = KAnonymityChecker.Check(rows, new[] { 0 }, k: 2);
        Assert.False(r.Satisfies);
        Assert.Single(r.ViolatingClassSizes);
        Assert.Equal(1, r.ViolatingClassSizes[0]);
    }

    [Fact]
    public void Check_ClassCountMatchesDistinctQiTuples()
    {
        var rows = Rows(
            new[] { "30", "M" }, new[] { "30", "M" }, new[] { "31", "F" });
        var r = KAnonymityChecker.Check(rows, new[] { 0, 1 }, k: 1);
        Assert.Equal(2, r.ClassCount);
    }

    [Fact]
    public void Check_OutOfRangeColumn_Throws()
    {
        var rows = Rows(new[] { "x" });
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            KAnonymityChecker.Check(rows, new[] { 5 }, 1));
    }

    [Fact]
    public void Check_RaggedRows_Throws()
    {
        var rows = Rows(new[] { "a", "b" }, new[] { "c" });
        Assert.Throws<ArgumentException>(() =>
            KAnonymityChecker.Check(rows, new[] { 0 }, 1));
    }

    [Fact]
    public void Check_EmptyRows_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            KAnonymityChecker.Check(Array.Empty<IReadOnlyList<string>>(), new[] { 0 }, 1));
    }

    [Fact]
    public void Check_KZero_Throws()
    {
        var rows = Rows(new[] { "x" });
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            KAnonymityChecker.Check(rows, new[] { 0 }, 0));
    }

    [Fact]
    public void Check_ReasonContainsNamespace()
    {
        var rows = Rows(new[] { "x" });
        var r = KAnonymityChecker.Check(rows, new[] { 0 }, 1);
        Assert.Contains("VL.cog.kanon", r.Reason);
    }
}
