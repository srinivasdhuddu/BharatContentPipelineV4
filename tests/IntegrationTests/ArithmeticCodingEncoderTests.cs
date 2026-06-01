using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class ArithmeticCodingEncoderTests
{
    [Fact]
    public void Encode_Decode_Roundtrip()
    {
        var probs = new double[] { 0.5, 0.3, 0.2 };
        var msg = new int[] { 0, 1, 2, 0, 1, 0 };
        var r = ArithmeticCodingEncoder.Encode(msg, probs);
        Assert.True(r.LowFinal < r.HighFinal);
        var decoded = ArithmeticCodingEncoder.Decode(r.CodeValue, msg.Length, probs);
        Assert.Equal(msg, decoded);
    }

    [Fact]
    public void Encode_BitsApproachEntropy()
    {
        // Uniform over alphabet of 4 -> entropy = 2 bits/symbol; for 10 symbols ~ 20 bits.
        var probs = new double[] { 0.25, 0.25, 0.25, 0.25 };
        var msg = new int[] { 0, 1, 2, 3, 0, 1, 2, 3, 0, 1 };
        var r = ArithmeticCodingEncoder.Encode(msg, probs);
        Assert.True(r.BitsUsed >= 19 && r.BitsUsed <= 22);
    }

    [Fact]
    public void Encode_Validates_Inputs()
    {
        var probs = new double[] { 0.5, 0.5 };
        Assert.Throws<ArgumentNullException>(() => ArithmeticCodingEncoder.Encode(null!, probs));
        Assert.Throws<ArgumentNullException>(() => ArithmeticCodingEncoder.Encode(new[] { 0 }, null!));
        Assert.Throws<ArgumentException>(() => ArithmeticCodingEncoder.Encode(new[] { 0 }, new double[] { 0.4, 0.4 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ArithmeticCodingEncoder.Encode(new[] { 5 }, probs));
    }
}
