// Bharat Cinema OS · Stage-1 Development · E1.A3 (D3) tests for the
// ProceduralGradientFrameSource.

using SharedLibrary.Intelligence.Lab.TierA.Frames;

namespace IntegrationTests.CinemaOSDev.TierA.Frames;

[Trait("Phase", "Dev-D3")]
public sealed class ProceduralGradientFrameSourceTests
{
    private const string OutDir = "C:/temp/bcp-cinema-frames-test";

    private static ProceduralGradientFrameSource Make() =>
        new(OutDir);

    [Fact]
    public void Produce_Returns_Single_Existing_Ppm_File()
    {
        var r = Make().Produce("seed-A", 64, 64);
        Assert.Single(r.FramePaths);
        Assert.True(System.IO.File.Exists(r.FramePaths[0]));
        Assert.EndsWith(".ppm", r.FramePaths[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Produce_Same_Inputs_Yield_Byte_Equal_Pixel_Stream()
    {
        var r1 = Make().Produce("seed-A", 64, 64);
        var r2 = Make().Produce("seed-A", 64, 64);
        Assert.Equal(r1.ContentHashHex, r2.ContentHashHex);
    }

    [Fact]
    public void Produce_Same_Inputs_Yield_Byte_Equal_File_Bytes()
    {
        var r1 = Make().Produce("seed-A", 64, 64);
        var b1 = System.IO.File.ReadAllBytes(r1.FramePaths[0]);
        var r2 = Make().Produce("seed-A", 64, 64);
        var b2 = System.IO.File.ReadAllBytes(r2.FramePaths[0]);
        Assert.Equal(b1.Length, b2.Length);
        for (int i = 0; i < b1.Length; i++)
        {
            Assert.True(b1[i] == b2[i],
                $"frame byte diff at {i}: {b1[i]:X2} vs {b2[i]:X2}");
        }
    }

    [Fact]
    public void Produce_Different_Seeds_Yield_Different_Pixels()
    {
        var r1 = Make().Produce("seed-A", 64, 64);
        var r2 = Make().Produce("seed-B", 64, 64);
        Assert.NotEqual(r1.ContentHashHex, r2.ContentHashHex);
    }

    [Fact]
    public void Produce_Ppm_Header_Is_Well_Formed_P6()
    {
        var r = Make().Produce("seed-A", 64, 64);
        using var fs = System.IO.File.OpenRead(r.FramePaths[0]);
        var head = new byte[3];
        var n = fs.Read(head, 0, 3);
        Assert.Equal(3, n);
        Assert.Equal((byte)'P', head[0]);
        Assert.Equal((byte)'6', head[1]);
        Assert.Equal((byte)'\n', head[2]);
    }

    [Fact]
    public void Produce_File_Size_Equals_Header_Plus_3xWxH()
    {
        const int w = 64, h = 64;
        var r = Make().Produce("seed-A", w, h);
        var info = new System.IO.FileInfo(r.FramePaths[0]);
        // Header for P6 64 64 / 255: "P6\n64 64\n255\n" = 13 bytes.
        // Total = 13 + 3 * 64 * 64 = 13 + 12288 = 12301.
        Assert.Equal(13L + (3L * w * h), info.Length);
    }

    [Fact]
    public void Produce_Rejects_Illegal_Dimensions()
    {
        var src = Make();
        Assert.Throws<ArgumentOutOfRangeException>(() => src.Produce("s", 63, 64));
        Assert.Throws<ArgumentOutOfRangeException>(() => src.Produce("s", 65, 64));
        Assert.Throws<ArgumentOutOfRangeException>(() => src.Produce("s", 64, 63));
        Assert.Throws<ArgumentOutOfRangeException>(() => src.Produce("s", 64, 65));
        Assert.Throws<ArgumentOutOfRangeException>(() => src.Produce("s", 64, 2000));
    }

    [Fact]
    public void Produce_Reason_Carries_Ns_And_Content_Prefix()
    {
        var r = Make().Produce("seed-A", 64, 64);
        Assert.Contains(ProceduralGradientFrameSource.Ns, r.Reason, StringComparison.Ordinal);
        Assert.Contains("content-prefix=", r.Reason, StringComparison.Ordinal);
        Assert.Contains("fake=false", r.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Produce_ContentHashHex_Is_64_Hex_Chars()
    {
        var r = Make().Produce("seed-A", 64, 64);
        Assert.Equal(64, r.ContentHashHex.Length);
        foreach (var c in r.ContentHashHex)
        {
            Assert.True(
                (c >= '0' && c <= '9') || (c >= 'A' && c <= 'F'),
                $"non-hex char: {c}");
        }
    }
}
