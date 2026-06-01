using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class ReedSolomonGf256Tests
{
    [Fact]
    public void Encode_Decode_Roundtrip_NoErrors()
    {
        var msg = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 };
        var enc = ReedSolomonGf256.Encode(msg, nsym: 4);
        Assert.Equal(8 + 4, enc.Codeword.Length);
        // Systematic: first k bytes equal the message.
        for (int i = 0; i < msg.Length; i++) Assert.Equal(msg[i], enc.Codeword[i]);

        var dec = ReedSolomonGf256.Decode(enc.Codeword, nsym: 4);
        Assert.True(dec.DecodeSuccess);
        Assert.Equal(0, dec.ErrorsCorrected);
        Assert.Equal(msg, dec.Message);
    }

    [Fact]
    public void Decode_CorrectsSingleByteError()
    {
        var msg = new byte[] { 0x10, 0x20, 0x30, 0x40, 0x50 };
        var enc = ReedSolomonGf256.Encode(msg, nsym: 4);
        var bad = (byte[])enc.Codeword.Clone();
        bad[2] ^= 0xAA;
        var dec = ReedSolomonGf256.Decode(bad, nsym: 4);
        Assert.True(dec.DecodeSuccess);
        Assert.Equal(1, dec.ErrorsCorrected);
        Assert.Equal(msg, dec.Message);
    }

    [Fact]
    public void Decode_CorrectsTwoByteErrors_With4ParityBytes()
    {
        var msg = new byte[] { 11, 22, 33, 44, 55, 66, 77, 88, 99, 110 };
        var enc = ReedSolomonGf256.Encode(msg, nsym: 4); // can correct up to 2 byte errors
        var bad = (byte[])enc.Codeword.Clone();
        bad[1] ^= 0x5A;
        bad[7] ^= 0xC3;
        var dec = ReedSolomonGf256.Decode(bad, nsym: 4);
        Assert.True(dec.DecodeSuccess);
        Assert.Equal(2, dec.ErrorsCorrected);
        Assert.Equal(msg, dec.Message);
    }

    [Fact]
    public void Encode_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => ReedSolomonGf256.Encode(null!, 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => ReedSolomonGf256.Encode(new byte[1], 0));
        Assert.Throws<ArgumentException>(() => ReedSolomonGf256.Encode(new byte[252], 4));
    }
}
