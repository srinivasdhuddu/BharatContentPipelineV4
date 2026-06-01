using System;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class HmacSha256ProjectorTests
{
    [Fact]
    public void Compute_Rfc4231_TestCase1()
    {
        // RFC 4231 test case 1:
        // key = 0x0b * 20, data = "Hi There"
        // HMAC-SHA-256 = b0344c61d8db38535ca8afceaf0bf12b881dc200c9833da726e9376c2e32cff7
        var key = new byte[20];
        for (int i = 0; i < 20; i++) key[i] = 0x0b;
        var data = Encoding.ASCII.GetBytes("Hi There");
        var r = HmacSha256Projector.Compute(key, data);
        Assert.Equal("b0344c61d8db38535ca8afceaf0bf12b881dc200c9833da726e9376c2e32cff7", r.MacHex);
    }

    [Fact]
    public void Compute_Rfc4231_TestCase2()
    {
        // RFC 4231 test case 2:
        // key = "Jefe", data = "what do ya want for nothing?"
        // HMAC-SHA-256 = 5bdcc146bf60754e6a042426089575c75a003f089d2739839dec58b964ec3843
        var key = Encoding.ASCII.GetBytes("Jefe");
        var data = Encoding.ASCII.GetBytes("what do ya want for nothing?");
        var r = HmacSha256Projector.Compute(key, data);
        Assert.Equal("5bdcc146bf60754e6a042426089575c75a003f089d2739839dec58b964ec3843", r.MacHex);
    }

    [Fact]
    public void Verify_ConstantTimeEquality()
    {
        var k = Encoding.UTF8.GetBytes("k");
        var m = Encoding.UTF8.GetBytes("m");
        var r1 = HmacSha256Projector.Compute(k, m);
        var r2 = HmacSha256Projector.Compute(k, m);
        Assert.True(HmacSha256Projector.Verify(r1.Mac, r2.Mac));
        var tampered = (byte[])r2.Mac.Clone();
        tampered[0] ^= 0xff;
        Assert.False(HmacSha256Projector.Verify(r1.Mac, tampered));
    }

    [Fact]
    public void Compute_NullInputs_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => HmacSha256Projector.Compute(null!, Array.Empty<byte>()));
        Assert.Throws<ArgumentNullException>(() => HmacSha256Projector.Compute(Array.Empty<byte>(), null!));
    }
}
