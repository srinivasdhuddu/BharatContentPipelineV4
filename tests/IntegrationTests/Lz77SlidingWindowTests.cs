using System;
using System.Collections.Generic;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class Lz77SlidingWindowTests
{
    [Fact]
    public void Encode_Decode_Roundtrip_Bytes()
    {
        var input = Encoding.UTF8.GetBytes("ABRACADABRAABRACADABRA");
        var enc = Lz77SlidingWindow.Encode(input);
        var dec = Lz77SlidingWindow.Decode(enc.Tokens);
        Assert.Equal(input, dec.Output);
    }

    [Fact]
    public void Encode_LongRun_ProducesMatchToken()
    {
        var input = new byte[64];
        for (int i = 0; i < input.Length; i++) input[i] = (byte)'A';
        var enc = Lz77SlidingWindow.Encode(input);
        // First token must be a literal 'A'; subsequent should include a match.
        Assert.True(enc.MatchCount >= 1);
        var dec = Lz77SlidingWindow.Decode(enc.Tokens);
        Assert.Equal(input, dec.Output);
    }

    [Fact]
    public void Decode_AllowsRunLengthMatches_LengthGreaterThanDistance()
    {
        // distance=1, length=5 from 'A' -> "AAAAA". Literal seed at position 0.
        var tokens = new List<Lz77Token>
        {
            new Lz77Literal((byte)'A'),
            new Lz77Match(1, 5)
        };
        var dec = Lz77SlidingWindow.Decode(tokens);
        Assert.Equal(Encoding.ASCII.GetBytes("AAAAAA"), dec.Output);
    }

    [Fact]
    public void Decode_Validates_BadDistance()
    {
        var tokens = new List<Lz77Token>
        {
            new Lz77Literal((byte)'A'),
            new Lz77Match(5, 2) // distance exceeds output buffer length
        };
        Assert.Throws<ArgumentException>(() => Lz77SlidingWindow.Decode(tokens));
    }
}
