// Bharat Cinema OS · Stage-1 Development · E1.A6 (D6) tests for
// the Tier-A Lab manifest sidecar round-trip.

using SharedLibrary.Intelligence.Lab.TierA.Stories;

namespace IntegrationTests.CinemaOSDev.TierA.Stories;

[Trait("Phase", "Dev-D6")]
public sealed class TierALabManifestSidecarTests
{
    private static string FreshDir() => System.IO.Path.Combine(
        System.IO.Path.GetTempPath(),
        $"bcp-cinema-sidecar-d6-{Guid.NewGuid():N}");

    private static TierALabManifestSidecar Sample() => new(
        Schema: TierALabManifestSidecarIo.SchemaTag,
        TierId: "T1_news",
        StoryTitle: "Tier-A Lab · T1 News short-form",
        Engine: "ffmpeg-kenburns",
        ProducerVersion: "tierA.lab.voiced-bgm.v1.A4",
        ScriptSource: "procedural-gradient-frames-with-audio",
        FrameContentHashHex: new string('F', 64),
        VoiceContentHashHex: new string('V', 64),
        BgmContentHashHex: new string('B', 64),
        AssetResolutionHashHex: new string('A', 64),
        SliceManifestHex: new string('M', 64),
        CacheHit: false,
        CacheKey: new string('K', 64),
        WallTimeMs: 1234,
        Mp4Path: "C:/tmp/T1_news.mp4",
        Mp4Sha256Hex: new string('5', 64),
        Mp4SizeBytes: 29585,
        Reason: "cinema.dev.tierA.story.manifest.sample");

    [Fact]
    public void Write_Then_Read_Round_Trips_Byte_Equal()
    {
        var dir = FreshDir();
        System.IO.Directory.CreateDirectory(dir);
        var path = System.IO.Path.Combine(dir, "T1_news.manifest.json");
        var src = Sample();
        TierALabManifestSidecarIo.Write(path, src);
        var got = TierALabManifestSidecarIo.Read(path);
        Assert.Equal(src, got);
    }

    [Fact]
    public void Sidecar_Schema_Tag_Is_v1()
    {
        Assert.Equal("tierA.lab.story.v1", TierALabManifestSidecarIo.SchemaTag);
    }

    [Fact]
    public void Written_File_Is_Non_Empty_Json()
    {
        var dir = FreshDir();
        System.IO.Directory.CreateDirectory(dir);
        var path = System.IO.Path.Combine(dir, "T1_news.manifest.json");
        TierALabManifestSidecarIo.Write(path, Sample());
        var text = System.IO.File.ReadAllText(path);
        Assert.True(text.Length > 0);
        Assert.StartsWith("{", text, StringComparison.Ordinal);
        Assert.Contains("\"T1_news\"", text, StringComparison.Ordinal);
        Assert.Contains("\"tierA.lab.story.v1\"", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Write_Null_Inputs_Throw()
    {
        Assert.Throws<ArgumentNullException>(() =>
            TierALabManifestSidecarIo.Write(null!, Sample()));
        Assert.Throws<ArgumentNullException>(() =>
            TierALabManifestSidecarIo.Write("path.json", null!));
    }

    [Fact]
    public void Read_Null_Path_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            TierALabManifestSidecarIo.Read(null!));
    }
}
