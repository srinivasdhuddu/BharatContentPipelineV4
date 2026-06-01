using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class LzssDictionaryProjectorTests
{
    [Fact]
    public void Encode_NoMatches_AllLiterals()
    {
        var r = LzssDictionaryProjector.Encode("abcd");
        Assert.Equal(4, r.LiteralCount);
        Assert.Equal(0, r.MatchCount);
    }

    [Fact]
    public void Encode_RepeatedSubstring_EmitsMatch()
    {
        var r = LzssDictionaryProjector.Encode("abcabcabc");
        Assert.True(r.MatchCount >= 1);
    }

    [Fact]
    public void Encode_Decode_RoundTrips()
    {
        const string s = "the quick brown fox jumps over the quick brown fox";
        var r = LzssDictionaryProjector.Encode(s);
        Assert.Equal(s, LzssDictionaryProjector.Decode(r.Tokens));
    }

    [Fact]
    public void Encode_AllSameChar_OverlapMatchesValid()
    {
        const string s = "aaaaaaaa";
        var r = LzssDictionaryProjector.Encode(s);
        Assert.Equal(s, LzssDictionaryProjector.Decode(r.Tokens));
    }

    [Fact]
    public void Encode_EmptyInput_NoTokens()
    {
        var r = LzssDictionaryProjector.Encode("");
        Assert.Empty(r.Tokens);
    }

    [Fact]
    public void Encode_NullThrows()
    {
        Assert.Throws<ArgumentNullException>(() => LzssDictionaryProjector.Encode(null!));
    }

    [Fact]
    public void Encode_BadParametersThrow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => LzssDictionaryProjector.Encode("x", windowSize: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => LzssDictionaryProjector.Encode("x", minMatch: 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => LzssDictionaryProjector.Encode("x", maxMatch: 1));
    }

    [Fact]
    public void Decode_BadDistance_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            LzssDictionaryProjector.Decode(new LzssToken[] { new LzssMatch(5, 2) }));
    }

    [Fact]
    public void Encode_ReasonContainsNamespace()
    {
        var r = LzssDictionaryProjector.Encode("abc");
        Assert.Contains("VL.cog.lzss", r.Reason);
    }

    [Fact]
    public void Decode_NullThrows()
    {
        Assert.Throws<ArgumentNullException>(() => LzssDictionaryProjector.Decode(null!));
    }
}
