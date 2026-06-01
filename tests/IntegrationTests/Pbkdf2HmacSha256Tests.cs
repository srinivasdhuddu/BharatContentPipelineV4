using System;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class Pbkdf2HmacSha256Tests
{
    [Fact]
    public void Derive_Rfc7914_TestVector_C1()
    {
        // RFC 7914 sec. 11, test vector for PBKDF2-HMAC-SHA-256:
        // P="passwd", S="salt", c=1, dkLen=64.
        // DK = 55ac046e56e3089fec1691c22544b605f94185216dde0465e68b9d57c20dacbc49ca9cccf179b645991664b39d77ef317c71b845b1e30bd509112041d3a19783
        var dk = Pbkdf2HmacSha256.DeriveUtf8("passwd", Encoding.UTF8.GetBytes("salt"), 1, 64);
        Assert.Equal(
            "55ac046e56e3089fec1691c22544b605f94185216dde0465e68b9d57c20dacbc" +
            "49ca9cccf179b645991664b39d77ef317c71b845b1e30bd509112041d3a19783",
            dk.DerivedKeyHex);
    }

    [Fact]
    public void Derive_Deterministic_AcrossCalls()
    {
        var pwd = Encoding.UTF8.GetBytes("hunter2");
        var salt = Encoding.UTF8.GetBytes("NaCl-NaCl-NaCl");
        var a = Pbkdf2HmacSha256.Derive(pwd, salt, 1000, 32);
        var b = Pbkdf2HmacSha256.Derive(pwd, salt, 1000, 32);
        Assert.Equal(a.DerivedKeyHex, b.DerivedKeyHex);
        Assert.Equal(32, a.DerivedKey.Length);
    }

    [Fact]
    public void Derive_DifferentSaltDifferentKey()
    {
        var pwd = Encoding.UTF8.GetBytes("hunter2");
        var a = Pbkdf2HmacSha256.Derive(pwd, Encoding.UTF8.GetBytes("salt-A"), 100, 32);
        var b = Pbkdf2HmacSha256.Derive(pwd, Encoding.UTF8.GetBytes("salt-B"), 100, 32);
        Assert.NotEqual(a.DerivedKeyHex, b.DerivedKeyHex);
    }

    [Fact]
    public void Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() =>
            Pbkdf2HmacSha256.Derive(null!, new byte[8], 1000, 32));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Pbkdf2HmacSha256.Derive(Array.Empty<byte>(), new byte[8], 0, 32));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Pbkdf2HmacSha256.Derive(Array.Empty<byte>(), new byte[8], 1000, 0));
    }
}
