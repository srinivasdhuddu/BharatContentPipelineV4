using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class MillerRabinPrimalityTests
{
    [Theory]
    [InlineData(2UL, true)]
    [InlineData(3UL, true)]
    [InlineData(4UL, false)]
    [InlineData(17UL, true)]
    [InlineData(25UL, false)]
    [InlineData(561UL, false)]    // Carmichael number
    [InlineData(1105UL, false)]   // Carmichael
    [InlineData(2147483647UL, true)] // M_31 Mersenne prime
    [InlineData(4294967291UL, true)] // largest 32-bit prime
    [InlineData(18446744073709551557UL, true)] // largest prime < 2^64
    [InlineData(1UL, false)]
    [InlineData(0UL, false)]
    public void IsPrime_KnownValues(ulong n, bool expected)
    {
        var r = MillerRabinPrimality.IsPrime(n);
        Assert.Equal(expected, r.IsProbablyPrime);
    }

    [Fact]
    public void IsPrime_LargePrime_RecognisedAsPrime()
    {
        // 2^61 - 1 is the Mersenne prime M_61.
        var r = MillerRabinPrimality.IsPrime(2305843009213693951UL);
        Assert.True(r.IsProbablyPrime);
    }

    [Fact]
    public void IsPrime_LargeComposite_RecognisedAsComposite()
    {
        // 10^18 + 9 = 1000000000000000009; 41 * 24390243902439025 + 0 ... let's pick a clean composite:
        // 999999999999999989 = 11 * 17 * 5347876092975069? Use a deterministic small product instead.
        ulong composite = 1000003UL * 1000033UL; // both prime, product composite
        var r = MillerRabinPrimality.IsPrime(composite);
        Assert.False(r.IsProbablyPrime);
    }
}
