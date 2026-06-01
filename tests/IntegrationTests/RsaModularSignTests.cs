using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;
using System.Numerics;

namespace IntegrationTests;

public class RsaModularSignTests
{
    // Toy RSA: p=61, q=53, n=3233, phi=3120, e=17, d=2753.
    private static readonly BigInteger N = 3233;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger D = 2753;

    [Fact]
    public void Sign_Verify_Roundtrip()
    {
        BigInteger m = 65;
        var s = RsaModularSign.Sign(m, D, N);
        Assert.Equal(BigInteger.ModPow(m, D, N), s);
        var recovered = BigInteger.ModPow(s, E, N);
        Assert.Equal(m, recovered);
    }

    [Fact]
    public void SignAndVerify_Reports_Ok()
    {
        BigInteger m = 1234;
        var res = RsaModularSign.SignAndVerify(m, D, E, N);
        Assert.True(res.VerificationOk);
    }

    [Fact]
    public void SignAndVerify_TamperedKey_Fails()
    {
        BigInteger m = 1234;
        var res = RsaModularSign.SignAndVerify(m, D + 1, E, N);
        Assert.False(res.VerificationOk);
    }

    [Fact]
    public void Validates_Inputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => RsaModularSign.Sign(0, D, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => RsaModularSign.Sign(N, D, N));
        Assert.Throws<ArgumentOutOfRangeException>(() => RsaModularSign.SignAndVerify(0, D, E, 1));
    }
}
