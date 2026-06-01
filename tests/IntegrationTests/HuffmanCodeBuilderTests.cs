using System;
using System.Collections.Generic;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class HuffmanCodeBuilderTests
{
    [Fact]
    public void Build_PrefixFree_NoCodeIsPrefixOfAnother()
    {
        var freqs = new Dictionary<char, int> { ['a'] = 5, ['b'] = 9, ['c'] = 12, ['d'] = 13, ['e'] = 16, ['f'] = 45 };
        var r = HuffmanCodeBuilder.Build(freqs);
        var codes = r.Codes.Values.ToList();
        foreach (var x in codes)
            foreach (var y in codes)
                if (x != y) Assert.False(y.StartsWith(x));
    }

    [Fact]
    public void Build_AverageLength_BoundedByEntropyPlusOne()
    {
        var freqs = new Dictionary<char, int> { ['a'] = 5, ['b'] = 9, ['c'] = 12, ['d'] = 13, ['e'] = 16, ['f'] = 45 };
        var r = HuffmanCodeBuilder.Build(freqs);
        Assert.True(r.AverageCodeLength >= r.Entropy);
        Assert.True(r.AverageCodeLength < r.Entropy + 1.0);
    }

    [Fact]
    public void Build_SingleSymbol_DegenerateCode()
    {
        var r = HuffmanCodeBuilder.Build(new Dictionary<char, int> { ['z'] = 7 });
        Assert.Equal("0", r.Codes['z']);
        Assert.Equal(0.0, r.Entropy, 9);
    }

    [Fact]
    public void Build_TwoSymbols_BothLength1()
    {
        var r = HuffmanCodeBuilder.Build(new Dictionary<char, int> { ['a'] = 1, ['b'] = 1 });
        Assert.All(r.Codes.Values, c => Assert.Single(c));
    }

    [Fact]
    public void Build_FrequentSymbol_HasShortestCode()
    {
        var r = HuffmanCodeBuilder.Build(new Dictionary<char, int>
        {
            ['a'] = 1, ['b'] = 1, ['c'] = 1, ['d'] = 100,
        });
        int dLen = r.Codes['d'].Length;
        Assert.True(dLen <= r.Codes['a'].Length);
        Assert.True(dLen <= r.Codes['b'].Length);
    }

    [Fact]
    public void Build_KraftEqualityHolds()
    {
        var freqs = new Dictionary<char, int> { ['a'] = 2, ['b'] = 3, ['c'] = 5, ['d'] = 7 };
        var r = HuffmanCodeBuilder.Build(freqs);
        double sum = r.Codes.Values.Sum(c => Math.Pow(2, -c.Length));
        Assert.Equal(1.0, sum, 9);
    }

    [Fact]
    public void Build_NegativeFrequency_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            HuffmanCodeBuilder.Build(new Dictionary<char, int> { ['a'] = 0, ['b'] = 1 }));
    }

    [Fact]
    public void Build_Empty_Throws()
    {
        Assert.Throws<ArgumentException>(() =>
            HuffmanCodeBuilder.Build(new Dictionary<char, int>()));
    }

    [Fact]
    public void Build_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => HuffmanCodeBuilder.Build(null!));
    }

    [Fact]
    public void Build_ReasonContainsNamespace()
    {
        var r = HuffmanCodeBuilder.Build(new Dictionary<char, int> { ['a'] = 1, ['b'] = 2 });
        Assert.Contains("VL.cog.huffman", r.Reason);
    }
}
