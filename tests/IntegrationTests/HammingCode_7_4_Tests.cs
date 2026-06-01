using System;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class HammingCode_7_4_Tests
{
    [Fact]
    public void Encode_Decode_Roundtrip_AllNibbles()
    {
        for (int d = 0; d < 16; d++)
        {
            var enc = HammingCode_7_4.Encode4(d);
            Assert.Equal(7, enc.Codeword.Length);
            var dec = HammingCode_7_4.Decode7(enc.Codeword);
            Assert.False(dec.HadError);
            Assert.Equal((byte)d, dec.Data[0]);
        }
    }

    [Fact]
    public void Decode_CorrectsSingleBitError_AtEveryPosition()
    {
        for (int d = 0; d < 16; d++)
        {
            var enc = HammingCode_7_4.Encode4(d);
            for (int flip = 0; flip < 7; flip++)
            {
                var corrupted = (byte[])enc.Codeword.Clone();
                corrupted[flip] ^= 1;
                var dec = HammingCode_7_4.Decode7(corrupted);
                Assert.True(dec.HadError);
                Assert.Equal(flip, dec.CorrectedBitIndex);
                Assert.Equal((byte)d, dec.Data[0]);
            }
        }
    }

    [Fact]
    public void Encode_Validates_Inputs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => HammingCode_7_4.Encode4(16));
        Assert.Throws<ArgumentOutOfRangeException>(() => HammingCode_7_4.Encode4(-1));
        Assert.Throws<ArgumentException>(() => HammingCode_7_4.Decode7(new byte[6]));
    }
}
