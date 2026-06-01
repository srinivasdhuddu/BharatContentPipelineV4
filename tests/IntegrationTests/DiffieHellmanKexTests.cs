using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;
using System.Numerics;

namespace IntegrationTests;

public class DiffieHellmanKexTests
{
    [Fact]
    public void Exchange_BothParties_AgreeOnSecret()
    {
        // Toy DH: p=23, g=5, a=4, b=3 -> shared secret = 18.
        var res = DiffieHellmanKex.Exchange(generator: 5, privA: 4, privB: 3, prime: 23);
        Assert.True(res.Agreement);
        Assert.Equal(new BigInteger(18), res.SharedSecret);
    }

    [Fact]
    public void PublicValue_Matches_ModExp()
    {
        var pub = DiffieHellmanKex.PublicValue(generator: 5, privateKey: 4, prime: 23);
        Assert.Equal(BigInteger.ModPow(5, 4, 23), pub);
    }

    [Fact]
    public void Exchange_LargerPrime_Works()
    {
        // RFC 5114 inspired toy prime (small enough to stay fast).
        BigInteger p = BigInteger.Parse("2147483647"); // Mersenne prime 2^31-1
        var res = DiffieHellmanKex.Exchange(generator: 7, privA: 12345, privB: 67890, prime: p);
        Assert.True(res.Agreement);
    }

    [Fact]
    public void Validates_Inputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DiffieHellmanKex.Exchange(5, 1, 1, prime: 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => DiffieHellmanKex.Exchange(generator: 1, 1, 1, prime: 23));
        Assert.Throws<ArgumentOutOfRangeException>(() => DiffieHellmanKex.Exchange(5, privA: 0, privB: 1, prime: 23));
        Assert.Throws<ArgumentOutOfRangeException>(() => DiffieHellmanKex.PublicValue(5, 0, 23));
    }
}
