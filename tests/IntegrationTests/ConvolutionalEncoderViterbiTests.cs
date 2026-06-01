using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class ConvolutionalEncoderViterbiTests
{
    [Fact]
    public void Encode_AllZeros_AllZeros()
    {
        var enc = ConvolutionalEncoderViterbi.Encode(new int[] { 0, 0, 0, 0 });
        Assert.Equal(12, enc.Length);
        foreach (var b in enc) Assert.Equal(0, b);
    }

    [Fact]
    public void EncodeDecode_NoNoise_Roundtrip()
    {
        var msg = new int[] { 1, 0, 1, 1, 0, 0, 1 };
        var enc = ConvolutionalEncoderViterbi.Encode(msg);
        var dec = ConvolutionalEncoderViterbi.Decode(enc, msg.Length);
        Assert.Equal(0, dec.FinalPathMetric);
        Assert.Equal(msg, dec.DecodedBits);
    }

    [Fact]
    public void Decode_SingleBitError_Corrects()
    {
        var msg = new int[] { 1, 1, 0, 1, 0, 1, 0, 0, 1 };
        var enc = ConvolutionalEncoderViterbi.Encode(msg);
        enc[5] ^= 1;
        var dec = ConvolutionalEncoderViterbi.Decode(enc, msg.Length);
        Assert.Equal(msg, dec.DecodedBits);
        Assert.Equal(1, dec.FinalPathMetric);
    }

    [Fact]
    public void Decode_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => ConvolutionalEncoderViterbi.Encode(null!));
        Assert.Throws<ArgumentNullException>(() => ConvolutionalEncoderViterbi.Decode(null!, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ConvolutionalEncoderViterbi.Decode(new int[6], -1));
        Assert.Throws<ArgumentException>(() => ConvolutionalEncoderViterbi.Decode(new int[5], 1));
    }
}
