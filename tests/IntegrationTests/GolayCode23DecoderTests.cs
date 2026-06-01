using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class GolayCode23DecoderTests
{
    [Fact]
    public void Encode_Decode_NoError_Roundtrip()
    {
        var msg = new int[] { 1, 0, 1, 1, 0, 0, 1, 0, 1, 1, 0, 1 };
        var c = GolayCode23Decoder.Encode(msg);
        Assert.Equal(23, c.Length);
        var d = GolayCode23Decoder.Decode(c);
        Assert.True(d.DecodingSuccess);
        Assert.Equal(0, d.ErrorsCorrected);
        Assert.Equal(c, d.CorrectedCodeword);
    }

    [Fact]
    public void Decode_TripleError_Corrects()
    {
        var msg = new int[] { 0, 1, 1, 0, 0, 1, 1, 0, 0, 0, 1, 1 };
        var c = GolayCode23Decoder.Encode(msg);
        var r = (int[])c.Clone();
        r[1] ^= 1; r[7] ^= 1; r[15] ^= 1;
        var d = GolayCode23Decoder.Decode(r);
        Assert.True(d.DecodingSuccess);
        Assert.Equal(3, d.ErrorsCorrected);
        Assert.Equal(c, d.CorrectedCodeword);
    }

    [Fact]
    public void Decode_AllZeroCodeword_Valid()
    {
        var c = new int[23];
        var d = GolayCode23Decoder.Decode(c);
        Assert.True(d.DecodingSuccess);
        Assert.Equal(0, d.ErrorsCorrected);
    }

    [Fact]
    public void Encode_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => GolayCode23Decoder.Encode(null!));
        Assert.Throws<ArgumentException>(() => GolayCode23Decoder.Encode(new int[5]));
        Assert.Throws<ArgumentNullException>(() => GolayCode23Decoder.Decode(null!));
        Assert.Throws<ArgumentException>(() => GolayCode23Decoder.Decode(new int[10]));
    }
}
