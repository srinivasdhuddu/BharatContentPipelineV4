using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class BchSyndromeDecoderTests
{
    [Fact]
    public void Decode_NoError_ReturnsSame()
    {
        // Hamming(7,4) m=3, n=7. Use codeword that is a valid codeword: all zeros is valid.
        var r = new int[7];
        var res = BchSyndromeDecoder.DecodeHamming(r, m: 3);
        Assert.Equal(0, res.ErrorsCorrected);
    }

    [Fact]
    public void Decode_SingleBitError_Corrects()
    {
        // Start from a codeword (all zero). Flip one bit at index 4.
        var r = new int[7];
        r[4] = 1;
        var res = BchSyndromeDecoder.DecodeHamming(r, m: 3);
        Assert.Equal(1, res.ErrorsCorrected);
        Assert.Equal(0, res.CorrectedCodeword[4]);
        for (int i = 0; i < 7; i++) Assert.Equal(0, res.CorrectedCodeword[i]);
    }

    [Fact]
    public void Decode_LargerCode_15Bit()
    {
        // Hamming(15,11). Inject error at position 9.
        var r = new int[15];
        r[9] = 1;
        var res = BchSyndromeDecoder.DecodeHamming(r, m: 4);
        Assert.Equal(1, res.ErrorsCorrected);
        Assert.Equal(0, res.CorrectedCodeword[9]);
    }

    [Fact]
    public void Decode_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => BchSyndromeDecoder.DecodeHamming(null!, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => BchSyndromeDecoder.DecodeHamming(new int[7], 1));
        Assert.Throws<ArgumentException>(() => BchSyndromeDecoder.DecodeHamming(new int[5], 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => BchSyndromeDecoder.DecodeHamming(new int[] { 0, 1, 2, 0, 0, 0, 0 }, 3));
    }
}
