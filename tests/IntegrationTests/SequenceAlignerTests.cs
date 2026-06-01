using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class SequenceAlignerTests
{
    [Fact]
    public void Align_IdenticalStrings_AllMatch()
    {
        var r = SequenceAligner.Align("abc", "abc");
        Assert.Equal(3, r.Matches);
        Assert.Equal(0, r.Mismatches);
        Assert.Equal(3, r.Score);
    }

    [Fact]
    public void Align_OneInsertion_RecoveredAsGap()
    {
        var r = SequenceAligner.Align("ab", "axb");
        // alignment: a-b vs axb -> 2 matches + 1 gap on A
        Assert.Equal(2, r.Matches);
        Assert.Equal(1, r.GapsA);
        Assert.Equal(0, r.GapsB);
    }

    [Fact]
    public void Align_AlignedLengthsEqual()
    {
        var r = SequenceAligner.Align("kitten", "sitting");
        Assert.Equal(r.AlignedA.Length, r.AlignedB.Length);
    }

    [Fact]
    public void Align_EmptyAgainstString_AllGapsOnA()
    {
        var r = SequenceAligner.Align("", "abc");
        Assert.Equal(3, r.GapsA);
        Assert.Equal(0, r.GapsB);
        Assert.Equal(3 * -1, r.Score);
    }

    [Fact]
    public void Align_StringAgainstEmpty_AllGapsOnB()
    {
        var r = SequenceAligner.Align("abc", "");
        Assert.Equal(0, r.GapsA);
        Assert.Equal(3, r.GapsB);
    }

    [Fact]
    public void Align_LengthsAreSet()
    {
        var r = SequenceAligner.Align("ab", "abc");
        Assert.Equal(2, r.LengthA);
        Assert.Equal(3, r.LengthB);
    }

    [Fact]
    public void Align_ReasonContainsNamespace()
    {
        var r = SequenceAligner.Align("a", "b");
        Assert.Contains("VL.cog.align", r.Reason);
    }

    [Fact]
    public void Align_RejectsNonNegativeMismatchPenalty()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SequenceAligner.Align("a", "b", mismatchPenalty: 0));
    }

    [Fact]
    public void Align_RejectsNonPositiveMatchScore()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SequenceAligner.Align("a", "b", matchScore: 0));
    }

    [Fact]
    public void Align_RejectsNullA()
    {
        Assert.Throws<ArgumentNullException>(() => SequenceAligner.Align(null!, "b"));
    }
}
