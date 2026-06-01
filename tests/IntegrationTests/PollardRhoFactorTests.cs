using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class PollardRhoFactorTests
{
    [Theory]
    [InlineData(15UL, new ulong[] { 3, 5 })]
    [InlineData(91UL, new ulong[] { 7, 13 })]
    [InlineData(8051UL, new ulong[] { 83, 97 })]
    [InlineData(1000000007UL * 1000000009UL, new ulong[] { 1000000007UL, 1000000009UL })]
    public void Factor_Composite_ReturnsNonTrivialFactor(ulong n, ulong[] expectedAny)
    {
        var r = PollardRhoFactor.Factor(n);
        Assert.True(r.Found);
        Assert.True(r.Factor > 1 && r.Factor < n);
        Assert.Equal(0UL, n % r.Factor);
        // Must be one of the expected primes, in either order.
        bool ok = false;
        foreach (var e in expectedAny) if (r.Factor == e) ok = true;
        Assert.True(ok, $"factor {r.Factor} not in expected set");
    }

    [Fact]
    public void Factor_EvenNumber_ReturnsTwo()
    {
        var r = PollardRhoFactor.Factor(1024);
        Assert.True(r.Found);
        Assert.Equal(2UL, r.Factor);
    }

    [Fact]
    public void Factor_Prime_ReturnsFoundFalse()
    {
        var r = PollardRhoFactor.Factor(1000000007UL);
        Assert.False(r.Found);
    }

    [Fact]
    public void Factor_Validates_Inputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PollardRhoFactor.Factor(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => PollardRhoFactor.Factor(1));
    }
}
