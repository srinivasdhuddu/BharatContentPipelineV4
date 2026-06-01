// Bharat Cinema OS · Stage-1 Development · E1.A5 (D5) tests for
// the FileRenderSliceCache round-trip.

using System.Collections.Immutable;
using SharedLibrary.Intelligence.Fusion;
using SharedLibrary.Intelligence.Lab.TierA.Cache;

namespace IntegrationTests.CinemaOSDev.TierA.Cache;

[Trait("Phase", "Dev-D5")]
public sealed class FileRenderSliceCacheTests
{
    private static string FreshDir() => System.IO.Path.Combine(
        System.IO.Path.GetTempPath(),
        $"bcp-cinema-cache-d5-{Guid.NewGuid():N}");

    private static RenderSlice Sample(string manifestHex = "DEAD") => new(
        TraceId: new KernelTraceId("T-1"),
        Engine: "ffmpeg-kenburns",
        ScriptSource: "procedural-gradient-frames-with-audio",
        CharacterBlends: ImmutableArray.Create("krishna", "arjuna"),
        HdriEnv: "sunset-meadow",
        CyclesShotIndices: ImmutableArray.Create(0, 1, 2),
        ManifestJsonHex: manifestHex.PadRight(64, '0'),
        Reason: "cinema.test.sample slice reason");

    [Fact]
    public void Miss_Before_Put()
    {
        var c = new FileRenderSliceCache(FreshDir());
        Assert.False(c.TryGet("DEAD0000", out _));
    }

    [Fact]
    public void Hit_After_Put_Returns_Byte_Equal_Slice()
    {
        var c = new FileRenderSliceCache(FreshDir());
        var src = Sample();
        c.Put("KEY-A", src);
        Assert.True(c.TryGet("KEY-A", out var got));
        Assert.Equal(src.TraceId.Value, got.TraceId.Value);
        Assert.Equal(src.Engine, got.Engine);
        Assert.Equal(src.ScriptSource, got.ScriptSource);
        Assert.Equal(src.HdriEnv, got.HdriEnv);
        Assert.Equal(src.ManifestJsonHex, got.ManifestJsonHex);
        Assert.Equal(src.Reason, got.Reason);
        Assert.Equal(src.CharacterBlends.Length, got.CharacterBlends.Length);
        for (int i = 0; i < src.CharacterBlends.Length; i++)
        {
            Assert.True(src.CharacterBlends[i] == got.CharacterBlends[i],
                $"blend[{i}] differs");
        }
        Assert.Equal(src.CyclesShotIndices.Length, got.CyclesShotIndices.Length);
        for (int i = 0; i < src.CyclesShotIndices.Length; i++)
        {
            Assert.True(src.CyclesShotIndices[i] == got.CyclesShotIndices[i],
                $"shot[{i}] differs");
        }
    }

    [Fact]
    public void Second_Instance_Over_Same_Directory_Hits()
    {
        var dir = FreshDir();
        new FileRenderSliceCache(dir).Put("KEY-B", Sample());
        var c2 = new FileRenderSliceCache(dir);
        Assert.True(c2.TryGet("KEY-B", out var got));
        Assert.Equal("ffmpeg-kenburns", got.Engine);
    }

    [Fact]
    public void Put_Writes_File_On_Disk()
    {
        var dir = FreshDir();
        var c = new FileRenderSliceCache(dir);
        c.Put("KEY-C", Sample());
        var file = System.IO.Path.Combine(dir, "KEY-C.json");
        Assert.True(System.IO.File.Exists(file));
        Assert.True(new System.IO.FileInfo(file).Length > 0);
    }

    [Fact]
    public void Put_Overwrites_Existing_Entry()
    {
        var c = new FileRenderSliceCache(FreshDir());
        c.Put("KEY-D", Sample(manifestHex: "AAAA"));
        c.Put("KEY-D", Sample(manifestHex: "BBBB"));
        Assert.True(c.TryGet("KEY-D", out var got));
        Assert.StartsWith("BBBB", got.ManifestJsonHex, StringComparison.Ordinal);
    }

    [Fact]
    public void Different_Keys_Are_Independent()
    {
        var c = new FileRenderSliceCache(FreshDir());
        c.Put("KEY-E1", Sample(manifestHex: "AAAA"));
        c.Put("KEY-E2", Sample(manifestHex: "BBBB"));
        Assert.True(c.TryGet("KEY-E1", out var got1));
        Assert.True(c.TryGet("KEY-E2", out var got2));
        Assert.StartsWith("AAAA", got1.ManifestJsonHex, StringComparison.Ordinal);
        Assert.StartsWith("BBBB", got2.ManifestJsonHex, StringComparison.Ordinal);
    }

    [Fact]
    public void Directory_Property_Is_Created()
    {
        var dir = FreshDir();
        var c = new FileRenderSliceCache(dir);
        Assert.True(System.IO.Directory.Exists(c.Directory));
        Assert.Equal(dir, c.Directory);
    }
}
