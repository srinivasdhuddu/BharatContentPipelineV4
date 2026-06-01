using System;
using System.Linq;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class EntropyMeterTests
{
    [Fact]
    public void Measure_UniformBinary_OneBit()
    {
        var r = EntropyMeter.Measure(new[] { "a", "b" });
        Assert.Equal(1.0, r.Entropy, 6);
        Assert.Equal(1.0, r.MaxEntropy, 6);
        Assert.Equal(1.0, r.Normalized, 6);
        Assert.Contains("VL.cog.entropy", r.Reason);
    }

    [Fact]
    public void Measure_Constant_ZeroEntropy()
    {
        var r = EntropyMeter.Measure(new[] { "x", "x", "x", "x" });
        Assert.Equal(0.0, r.Entropy, 6);
        Assert.Equal(1, r.Cardinality);
        Assert.Equal(0.0, r.MaxEntropy);
        Assert.Equal(0.0, r.Normalized);
    }

    [Fact]
    public void Measure_FourEqual_TwoBits()
    {
        var r = EntropyMeter.Measure(new[] { "a", "b", "c", "d" });
        Assert.Equal(2.0, r.Entropy, 6);
        Assert.Equal(2.0, r.MaxEntropy, 6);
        Assert.Equal(1.0, r.Normalized, 6);
    }

    [Fact]
    public void Measure_DistributionMatchesCounts()
    {
        var r = EntropyMeter.Measure(new[] { "a", "a", "b" });
        var a = r.Distribution.Single(x => x.Symbol == "a");
        var b = r.Distribution.Single(x => x.Symbol == "b");
        Assert.Equal(2, a.Count);
        Assert.Equal(2.0 / 3.0, a.Probability, 6);
        Assert.Equal(1, b.Count);
    }

    [Fact]
    public void Measure_NormalizedBetweenZeroAndOne()
    {
        var r = EntropyMeter.Measure(new[] { "a", "a", "a", "b" });
        Assert.InRange(r.Normalized, 0.0, 1.0);
        Assert.True(r.Normalized < 1.0);
    }

    [Fact]
    public void Measure_FirstSeenOrderPreserved()
    {
        var r = EntropyMeter.Measure(new[] { "z", "a", "z", "m" });
        Assert.Equal("z", r.Distribution[0].Symbol);
        Assert.Equal("a", r.Distribution[1].Symbol);
        Assert.Equal("m", r.Distribution[2].Symbol);
    }

    [Fact]
    public void Measure_EmptyInput_Throws()
    {
        Assert.Throws<ArgumentException>(() => EntropyMeter.Measure(Array.Empty<string>()));
    }

    [Fact]
    public void Measure_NullInput_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => EntropyMeter.Measure(null!));
    }

    [Fact]
    public void Measure_BlankSymbol_Throws()
    {
        Assert.Throws<ArgumentException>(() => EntropyMeter.Measure(new[] { " " }));
    }

    [Fact]
    public void Measure_ProbabilitiesSumToOne()
    {
        var r = EntropyMeter.Measure(new[] { "a", "b", "c", "a", "b", "c" });
        Assert.Equal(1.0, r.Distribution.Sum(d => d.Probability), 6);
    }
}
