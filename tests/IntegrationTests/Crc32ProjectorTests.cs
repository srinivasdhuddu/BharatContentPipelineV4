using System;
using System.Text;
using SharedLibrary.Intelligence.VideoLab;
using Xunit;

namespace IntegrationTests;

public class Crc32ProjectorTests
{
    [Fact]
    public void Compute_EmptyInput_IsZero()
    {
        var r = Crc32Projector.Compute(Array.Empty<byte>());
        Assert.Equal(0u, r.Value);
    }

    [Fact]
    public void Compute_KnownAnswer_123456789()
    {
        // IEEE 802.3 CRC-32 well-known test vector: "123456789" -> 0xCBF43926.
        var r = Crc32Projector.Compute(Encoding.ASCII.GetBytes("123456789"));
        Assert.Equal(0xCBF43926u, r.Value);
        Assert.Equal("cbf43926", r.HexBigEndian);
    }

    [Fact]
    public void Compute_KnownAnswer_LowerA()
    {
        // CRC-32("a") = 0xE8B7BE43.
        var r = Crc32Projector.Compute(Encoding.ASCII.GetBytes("a"));
        Assert.Equal(0xE8B7BE43u, r.Value);
    }

    [Fact]
    public void Compute_NullThrows()
    {
        Assert.Throws<ArgumentNullException>(() => Crc32Projector.Compute((byte[])null!));
    }
}
