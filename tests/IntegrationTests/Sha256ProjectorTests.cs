using System;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class Sha256ProjectorTests
{
    [Fact]
    public void HashUtf8_EmptyString_MatchesNistKnownAnswer()
    {
        // FIPS 180-4 known answer: SHA-256("") = e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855
        var r = Sha256Projector.HashUtf8(string.Empty);
        Assert.Equal("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", r.DigestHex);
        Assert.Equal(32, r.Digest.Length);
    }

    [Fact]
    public void HashUtf8_Abc_MatchesNistKnownAnswer()
    {
        // FIPS 180-4 known answer: SHA-256("abc") = ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad
        var r = Sha256Projector.HashUtf8("abc");
        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", r.DigestHex);
    }

    [Fact]
    public void Hash_Deterministic()
    {
        var data = Encoding.UTF8.GetBytes("BharatContentPipelineV3");
        Assert.Equal(Sha256Projector.Hash(data).DigestHex, Sha256Projector.Hash(data).DigestHex);
    }

    [Fact]
    public void Hash_NullInput_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => Sha256Projector.Hash(null!));
        Assert.Throws<ArgumentNullException>(() => Sha256Projector.HashUtf8(null!));
    }
}
