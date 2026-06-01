using SharedLibrary.Intelligence.VideoLab;
using Xunit;
using System;

namespace IntegrationTests;

public class Blake2bHashTests
{
    [Fact]
    public void Hash_EmptyInput_KnownAnswer()
    {
        // RFC 7693 KAT: BLAKE2b-512 of empty input.
        var expectedHex = "786a02f742015903c6c6fd852552d272912f4740e15847618a86e217f71f5419" +
                          "d25e1031afee585313896444934eb04b903a685b1448b755d56f701afe9be2ce";
        var res = Blake2bHash.Hash(Array.Empty<byte>(), 64);
        Assert.Equal(64, res.Digest.Length);
        Assert.Equal(expectedHex, ToHex(res.Digest));
    }

    [Fact]
    public void Hash_DifferentInputs_DifferentDigests()
    {
        var a = Blake2bHash.Hash(new byte[] { 1, 2, 3 }, 32).Digest;
        var b = Blake2bHash.Hash(new byte[] { 1, 2, 4 }, 32).Digest;
        Assert.NotEqual(ToHex(a), ToHex(b));
    }

    [Fact]
    public void Hash_LongInput_SpansMultipleBlocks()
    {
        var data = new byte[300];
        for (int i = 0; i < data.Length; i++) data[i] = (byte)i;
        var res = Blake2bHash.Hash(data, 64);
        Assert.Equal(64, res.DigestBytes);
    }

    [Fact]
    public void Hash_Validates_Inputs()
    {
        Assert.Throws<ArgumentNullException>(() => Blake2bHash.Hash(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => Blake2bHash.Hash(Array.Empty<byte>(), 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Blake2bHash.Hash(Array.Empty<byte>(), 65));
    }

    private static string ToHex(byte[] b)
    {
        var sb = new System.Text.StringBuilder(b.Length * 2);
        foreach (var x in b) sb.Append(x.ToString("x2"));
        return sb.ToString();
    }
}
