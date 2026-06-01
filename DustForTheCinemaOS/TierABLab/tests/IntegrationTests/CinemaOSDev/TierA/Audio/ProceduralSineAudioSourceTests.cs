// Bharat Cinema OS · Stage-1 Development · E1.A4 (D4) tests for the
// ProceduralSineAudioSource.

using SharedLibrary.Intelligence.Lab.TierA.Audio;

namespace IntegrationTests.CinemaOSDev.TierA.Audio;

[Trait("Phase", "Dev-D4")]
public sealed class ProceduralSineAudioSourceTests
{
    private const string OutDir = "C:/temp/bcp-cinema-audio-test";

    private static ProceduralSineAudioSource MakeVoice() =>
        new(AudioRole.Voice, OutDir);
    private static ProceduralSineAudioSource MakeBgm() =>
        new(AudioRole.Bgm, OutDir);

    [Fact]
    public void Produce_Returns_Existing_Wav_File()
    {
        var r = MakeVoice().Produce("seed-A", 500);
        Assert.True(System.IO.File.Exists(r.FilePath));
        Assert.EndsWith(".wav", r.FilePath, StringComparison.Ordinal);
        Assert.Equal(500, r.DurationMs);
    }

    [Fact]
    public void Produce_Wav_Header_Starts_With_RIFF_And_WAVE()
    {
        var r = MakeVoice().Produce("seed-A", 200);
        using var fs = System.IO.File.OpenRead(r.FilePath);
        var head = new byte[12];
        Assert.Equal(12, fs.Read(head, 0, 12));
        Assert.Equal((byte)'R', head[0]); Assert.Equal((byte)'I', head[1]);
        Assert.Equal((byte)'F', head[2]); Assert.Equal((byte)'F', head[3]);
        Assert.Equal((byte)'W', head[8]); Assert.Equal((byte)'A', head[9]);
        Assert.Equal((byte)'V', head[10]); Assert.Equal((byte)'E', head[11]);
    }

    [Fact]
    public void Produce_Same_Inputs_Yield_Byte_Equal_Pcm_Hash()
    {
        var r1 = MakeVoice().Produce("seed-A", 500);
        var r2 = MakeVoice().Produce("seed-A", 500);
        Assert.Equal(r1.ContentHashHex, r2.ContentHashHex);
    }

    [Fact]
    public void Produce_Different_Seeds_Yield_Different_Pcm()
    {
        var r1 = MakeVoice().Produce("seed-A", 500);
        var r2 = MakeVoice().Produce("seed-B", 500);
        Assert.NotEqual(r1.ContentHashHex, r2.ContentHashHex);
    }

    [Fact]
    public void Produce_Different_Roles_Yield_Different_Pcm()
    {
        var v = MakeVoice().Produce("seed-A", 500);
        var b = MakeBgm().Produce("seed-A", 500);
        Assert.NotEqual(v.ContentHashHex, b.ContentHashHex);
    }

    [Fact]
    public void Produce_File_Size_Matches_44_Plus_2xSampleCount()
    {
        const int durMs = 500;
        var r = MakeVoice().Produce("seed-A", durMs);
        var info = new System.IO.FileInfo(r.FilePath);
        // 24000 Hz * 0.5 s = 12000 samples * 2 bytes/sample = 24000.
        // WAV header = 44 bytes. Total = 24044.
        int expectedSamples = ProceduralSineAudioSource.SampleRateHz * durMs / 1000;
        Assert.Equal(44L + (2L * expectedSamples), info.Length);
    }

    [Fact]
    public void Produce_ContentHashHex_Is_64_Hex_Chars()
    {
        var r = MakeVoice().Produce("seed-A", 500);
        Assert.Equal(64, r.ContentHashHex.Length);
    }

    [Theory]
    [InlineData(99)]
    [InlineData(60_001)]
    [InlineData(0)]
    [InlineData(-1)]
    public void Produce_Rejects_Illegal_Duration(int dur)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MakeVoice().Produce("s", dur));
    }

    [Fact]
    public void Produce_Reason_Carries_Ns_And_Role_And_Content_Prefix()
    {
        var r = MakeVoice().Produce("seed-A", 500);
        Assert.Contains(ProceduralSineAudioSource.Ns, r.Reason, StringComparison.Ordinal);
        Assert.Contains("role=Voice", r.Reason, StringComparison.Ordinal);
        Assert.Contains("content-prefix=", r.Reason, StringComparison.Ordinal);
        Assert.Contains("fake=false", r.Reason, StringComparison.Ordinal);
    }
}
