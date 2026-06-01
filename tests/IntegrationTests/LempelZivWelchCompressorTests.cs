using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;
using System.Text;

namespace IntegrationTests;

public class LempelZivWelchCompressorTests
{
    [Fact]
    public void Compress_Decompress_Roundtrip()
    {
        var data = Encoding.ASCII.GetBytes("TOBEORNOTTOBEORTOBEORNOT");
        var c = LempelZivWelchCompressor.Compress(data);
        var d = LempelZivWelchCompressor.Decompress(c.Codes);
        Assert.Equal(data, d);
    }

    [Fact]
    public void Compress_RepetitivePattern_ShorterThanInput()
    {
        var data = Encoding.ASCII.GetBytes(new string('A', 100));
        var c = LempelZivWelchCompressor.Compress(data);
        Assert.True(c.Codes.Length < data.Length);
        var d = LempelZivWelchCompressor.Decompress(c.Codes);
        Assert.Equal(data, d);
    }

    [Fact]
    public void Compress_EmptyData_EmptyCodes()
    {
        var c = LempelZivWelchCompressor.Compress(Array.Empty<byte>());
        Assert.Empty(c.Codes);
    }

    [Fact]
    public void Compress_Decompress_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => LempelZivWelchCompressor.Compress(null!));
        Assert.Throws<ArgumentNullException>(() => LempelZivWelchCompressor.Decompress(null!));
    }
}
