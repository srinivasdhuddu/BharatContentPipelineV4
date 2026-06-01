using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class RleProjectorTests
{
    [Fact]
    public void Encode_RepeatedRun_CollapsedIntoOneRun()
    {
        var r = RleProjector.Encode("aaaa");
        Assert.Single(r.Runs);
        Assert.Equal(new RleRun('a', 4), r.Runs[0]);
    }

    [Fact]
    public void Encode_AlternatingChars_UnitRuns()
    {
        var r = RleProjector.Encode("abab");
        Assert.Equal(4, r.Runs.Count);
        Assert.All(r.Runs, run => Assert.Equal(1, run.Length));
    }

    [Fact]
    public void Encode_Empty_ReturnsEmpty()
    {
        var r = RleProjector.Encode("");
        Assert.Empty(r.Runs);
        Assert.Equal(0, r.OutputSymbols);
    }

    [Fact]
    public void Encode_Decode_RoundTrips()
    {
        const string s = "aaabbbccccccccddddee";
        var r = RleProjector.Encode(s);
        Assert.Equal(s, RleProjector.Decode(r.Runs));
    }

    [Fact]
    public void Encode_CompressionRatioMatchesDefinition()
    {
        var r = RleProjector.Encode("aaabb");
        // 2 runs -> output 4 numbers; ratio = 5/4.
        Assert.Equal(1.25, r.CompressionRatio, 9);
    }

    [Fact]
    public void Encode_NullThrows()
    {
        Assert.Throws<ArgumentNullException>(() => RleProjector.Encode(null!));
    }

    [Fact]
    public void Decode_NullThrows()
    {
        Assert.Throws<ArgumentNullException>(() => RleProjector.Decode(null!));
    }

    [Fact]
    public void Decode_ZeroLength_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            RleProjector.Decode(new[] { new RleRun('a', 0) }));
    }

    [Fact]
    public void Encode_PreservesTotalLength()
    {
        var r = RleProjector.Encode("aabbbcccc");
        Assert.Equal(9, r.Runs.Sum(x => x.Length));
    }

    [Fact]
    public void Encode_ReasonContainsNamespace()
    {
        var r = RleProjector.Encode("aaa");
        Assert.Contains("VL.cog.rle", r.Reason);
    }
}
