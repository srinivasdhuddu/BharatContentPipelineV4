using System;
using System.Collections.Generic;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ArithmeticCodingProjectorTests
{
    [Fact]
    public void Encode_MidpointInsideInterval()
    {
        var freqs = new Dictionary<char, int> { ['a'] = 1, ['b'] = 1, ['c'] = 1 };
        var r = ArithmeticCodingProjector.Encode("abc".ToCharArray(), freqs);
        Assert.True(r.Midpoint > r.Low && r.Midpoint < r.High);
    }

    [Fact]
    public void Encode_IntervalNarrowsWithLength()
    {
        var freqs = new Dictionary<char, int> { ['a'] = 1, ['b'] = 1 };
        var r1 = ArithmeticCodingProjector.Encode("ab".ToCharArray(), freqs);
        var r2 = ArithmeticCodingProjector.Encode("ababab".ToCharArray(), freqs);
        Assert.True((r2.High - r2.Low) < (r1.High - r1.Low));
    }

    [Fact]
    public void Encode_IntervalWithinUnitInterval()
    {
        var freqs = new Dictionary<char, int> { ['a'] = 3, ['b'] = 1 };
        var r = ArithmeticCodingProjector.Encode("aab".ToCharArray(), freqs);
        Assert.True(r.Low >= 0 && r.High <= 1);
    }

    [Fact]
    public void Encode_SingleCharRangeMatchesCumulative()
    {
        var freqs = new Dictionary<char, int> { ['a'] = 1, ['b'] = 3 };
        // total=4, 'a' -> [0, 0.25), 'b' -> [0.25, 1).
        var r = ArithmeticCodingProjector.Encode("b".ToCharArray(), freqs);
        Assert.Equal(0.25, r.Low, 9);
        Assert.Equal(1.0, r.High, 9);
    }

    [Fact]
    public void Encode_HighFreqSymbol_GivesWiderInterval()
    {
        var freqs = new Dictionary<char, int> { ['a'] = 99, ['b'] = 1 };
        var rA = ArithmeticCodingProjector.Encode("a".ToCharArray(), freqs);
        var rB = ArithmeticCodingProjector.Encode("b".ToCharArray(), freqs);
        Assert.True((rA.High - rA.Low) > (rB.High - rB.Low));
    }

    [Fact]
    public void Encode_UnknownSymbol_Throws()
    {
        var freqs = new Dictionary<char, int> { ['a'] = 1 };
        Assert.Throws<ArgumentException>(() =>
            ArithmeticCodingProjector.Encode("z".ToCharArray(), freqs));
    }

    [Fact]
    public void Encode_EmptyInput_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            ArithmeticCodingProjector.Encode(Array.Empty<char>(),
                new Dictionary<char, int> { ['a'] = 1 }));
    }

    [Fact]
    public void Encode_EmptyFrequencies_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            ArithmeticCodingProjector.Encode("a".ToCharArray(), new Dictionary<char, int>()));
    }

    [Fact]
    public void Encode_NonPositiveFreq_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ArithmeticCodingProjector.Encode("a".ToCharArray(),
                new Dictionary<char, int> { ['a'] = 0 }));
    }

    [Fact]
    public void Encode_ReasonContainsNamespace()
    {
        var r = ArithmeticCodingProjector.Encode("a".ToCharArray(),
            new Dictionary<char, int> { ['a'] = 1 });
        Assert.Contains("VL.cog.arith", r.Reason);
    }
}
