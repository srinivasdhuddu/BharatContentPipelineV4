using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class MotifExtractorTests
{
    [Fact]
    public void Extract_FindsTopMotif()
    {
        var r = MotifExtractor.Extract("abcabcabc", motifLength: 3);
        Assert.Equal("abc", r.TopMotif);
        Assert.Equal(3, r.TopCount);
    }

    [Fact]
    public void Extract_DistinctCount()
    {
        // sliding 3-grams of "abcabd" -> "abc","bca","cab","abd" -> 4 distinct
        var r = MotifExtractor.Extract("abcabd", motifLength: 3);
        Assert.Equal(4, r.DistinctCount);
    }

    [Fact]
    public void Extract_RepeatedCount()
    {
        // "abcabcab" -> "abc","bca","cab","abc","bca","cab" -> repeated all 3 (count>1)
        var r = MotifExtractor.Extract("abcabcab", motifLength: 3);
        Assert.Equal(3, r.RepeatedCount);
    }

    [Fact]
    public void Extract_TopOrderedByCountDesc()
    {
        var r = MotifExtractor.Extract("aaabaa", motifLength: 2);
        for (int i = 1; i < r.Top.Count; i++)
            Assert.True(r.Top[i - 1].Count >= r.Top[i].Count);
    }

    [Fact]
    public void Extract_TopKLimitsResults()
    {
        var r = MotifExtractor.Extract("abcdef", motifLength: 1, topK: 2);
        Assert.Equal(2, r.Top.Count);
    }

    [Fact]
    public void Extract_MotifLengthIsRecorded()
    {
        var r = MotifExtractor.Extract("abcabc", motifLength: 2);
        Assert.Equal(2, r.MotifLength);
        Assert.All(r.Top, m => Assert.Equal(2, m.Length));
    }

    [Fact]
    public void Extract_ReasonContainsNamespace()
    {
        var r = MotifExtractor.Extract("aaaa", motifLength: 2);
        Assert.Contains("VL.cog.motif", r.Reason);
    }

    [Fact]
    public void Extract_RejectsMotifLongerThanSequence()
    {
        Assert.Throws<ArgumentException>(() => MotifExtractor.Extract("ab", motifLength: 3));
    }

    [Fact]
    public void Extract_RejectsNonPositiveMotifLength()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => MotifExtractor.Extract("ab", motifLength: 0));
    }

    [Fact]
    public void Extract_RejectsNonPositiveTopK()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MotifExtractor.Extract("ab", motifLength: 1, topK: 0));
    }
}
