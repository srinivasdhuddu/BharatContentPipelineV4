// Bharat Five-Tier Local Cinematic Epic — V3 R04 SourceVoiceGender tests.
//
// Synthetic-sine-wave verification of the F0 autocorrelation classifier:
// generate a known-frequency mono PCM-16 wav at 22 050 Hz, classify it,
// assert the band — exactly mirroring what the integration audit does on
// real Sarvam wavs.
//
// Plus end-to-end checks for the R04 wiring through EditorAgent.PostRenderAudit:
//   * wrong-gender wav fails loud (would have caught a Sarvam map regression)
//   * unmapped speaker warns (does not block)
//   * silence/noise is inconclusive (warning, not Fail)

using System.Buffers.Binary;

namespace IntegrationTests.FiveTier;

[Trait("Tier", "B")]
[Trait("Component", "EditorAgent")]
[Trait("Rule", "R04")]
public sealed class WavGenderClassifier_Tests
{
    private const int SampleRate = 22050;

    [Theory(DisplayName = "F0 estimator classifies modal male pitch (~120 Hz) as Male")]
    [InlineData(110.0)]
    [InlineData(120.0)]
    [InlineData(140.0)]
    public void Classifier_Male_Band(double f0Hz)
    {
        var path = WriteSineWav(f0Hz, durationSec: 2.0);
        try
        {
            var result = WavGenderClassifier.Classify(path);
            result.Gender.Should().Be(AudioGender.Male, result.Detail);
            result.MedianF0Hz.Should().BeApproximately(f0Hz, 5.0);
            result.VoicedFrameCount.Should().BeGreaterThan(0);
        }
        finally { File.Delete(path); }
    }

    [Theory(DisplayName = "F0 estimator classifies modal female pitch (~210 Hz) as Female")]
    [InlineData(195.0)]
    [InlineData(210.0)]
    [InlineData(240.0)]
    public void Classifier_Female_Band(double f0Hz)
    {
        var path = WriteSineWav(f0Hz, durationSec: 2.0);
        try
        {
            var result = WavGenderClassifier.Classify(path);
            result.Gender.Should().Be(AudioGender.Female, result.Detail);
            result.MedianF0Hz.Should().BeApproximately(f0Hz, 5.0);
        }
        finally { File.Delete(path); }
    }

    [Theory(DisplayName = "F0 estimator returns Unknown in the hysteresis gap (155–185 Hz)")]
    [InlineData(160.0)]
    [InlineData(170.0)]
    [InlineData(180.0)]
    public void Classifier_Hysteresis_Gap(double f0Hz)
    {
        var path = WriteSineWav(f0Hz, durationSec: 2.0);
        try
        {
            var result = WavGenderClassifier.Classify(path);
            result.Gender.Should().Be(AudioGender.Unknown, result.Detail);
        }
        finally { File.Delete(path); }
    }

    [Fact(DisplayName = "F0 estimator returns Unknown for pure silence")]
    public void Classifier_Silence_Inconclusive()
    {
        var path = WriteSineWav(120.0, durationSec: 2.0, amplitude: 0.0);
        try
        {
            var result = WavGenderClassifier.Classify(path);
            result.Gender.Should().Be(AudioGender.Unknown);
            result.VoicedFrameCount.Should().Be(0);
        }
        finally { File.Delete(path); }
    }

    [Fact(DisplayName = "R04 SourceVoiceGender — wrong-gender wav fails loud")]
    public void R04_WrongGender_Fails()
    {
        // Stage a fake output tree where voice/t_b01.wav is a 210 Hz tone (♀)
        // but the speaker map says 'krishna' (♂). R04 must Fail.
        var (root, voiceDir, _, _) = StageOutputTree("t", beatCount: 1);
        try
        {
            var wavPath = Path.Combine(voiceDir, "t_b01.wav");
            File.Delete(wavPath);
            File.Copy(WriteSineWav(210.0, durationSec: 2.0), wavPath, overwrite: true);
            // bump shot mp4 + final to be newer than the new wav (so R03 stays green)
            var now = DateTime.UtcNow;
            File.SetLastWriteTimeUtc(Path.Combine(root, "shots", "t_b01.mp4"), now.AddSeconds(2));
            File.SetLastWriteTimeUtc(Path.Combine(root, "t.mp4"), now.AddSeconds(3));

            var report = EditorAgent.PostRenderAudit("t", 1, root, beatSpeaker: _ => "krishna");

            report.Pass.Should().BeFalse(report.ToHumanString());
            report.Findings.Should().Contain(f =>
                f.Rule == "R04 SourceVoiceGender" &&
                f.Severity == EditorSeverity.Fail &&
                f.Beat == 0 &&
                f.Detail.Contains("expected Male") &&
                f.Detail.Contains("Female"));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact(DisplayName = "R04 SourceVoiceGender — correct-gender wav passes (R03 + R04 both green)")]
    public void R04_CorrectGender_Passes()
    {
        var (root, voiceDir, _, _) = StageOutputTree("t", beatCount: 1);
        try
        {
            var wavPath = Path.Combine(voiceDir, "t_b01.wav");
            File.Delete(wavPath);
            File.Copy(WriteSineWav(120.0, durationSec: 2.0), wavPath, overwrite: true);
            var now = DateTime.UtcNow;
            File.SetLastWriteTimeUtc(Path.Combine(root, "shots", "t_b01.mp4"), now.AddSeconds(2));
            File.SetLastWriteTimeUtc(Path.Combine(root, "t.mp4"), now.AddSeconds(3));

            var report = EditorAgent.PostRenderAudit("t", 1, root, beatSpeaker: _ => "krishna");

            report.Pass.Should().BeTrue(report.ToHumanString());
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact(DisplayName = "R04 SourceVoiceGender — unmapped speaker warns (does not Fail)")]
    public void R04_UnmappedSpeaker_Warns()
    {
        var (root, voiceDir, _, _) = StageOutputTree("t", beatCount: 1);
        try
        {
            var wavPath = Path.Combine(voiceDir, "t_b01.wav");
            File.Delete(wavPath);
            File.Copy(WriteSineWav(120.0, durationSec: 2.0), wavPath, overwrite: true);
            var now = DateTime.UtcNow;
            File.SetLastWriteTimeUtc(Path.Combine(root, "shots", "t_b01.mp4"), now.AddSeconds(2));
            File.SetLastWriteTimeUtc(Path.Combine(root, "t.mp4"), now.AddSeconds(3));

            var report = EditorAgent.PostRenderAudit("t", 1, root, beatSpeaker: _ => "unknown_speaker");

            report.Pass.Should().BeTrue(report.ToHumanString());
            report.Findings.Should().Contain(f =>
                f.Rule == "R04 SourceVoiceGender" &&
                f.Severity == EditorSeverity.Warning);
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    // ---------- helpers --------------------------------------------------

    private static (string Root, string VoiceDir, string ShotsDir, string FinalMp4) StageOutputTree(
        string testId, int beatCount)
    {
        var root = Path.Combine(Path.GetTempPath(), "bharat-r04-tests", Guid.NewGuid().ToString("N"));
        var voiceDir = Path.Combine(root, "voice");
        var shotsDir = Path.Combine(root, "shots");
        Directory.CreateDirectory(voiceDir);
        Directory.CreateDirectory(shotsDir);
        var t0 = DateTime.UtcNow.AddMinutes(-5);
        for (int i = 1; i <= beatCount; i++)
        {
            var wavPath = Path.Combine(voiceDir, $"{testId}_b{i:D2}.wav");
            File.Copy(WriteSineWav(120.0, 2.0), wavPath, overwrite: true);
            File.SetLastWriteTimeUtc(wavPath, t0);
            var shotPath = Path.Combine(shotsDir, $"{testId}_b{i:D2}.mp4");
            File.WriteAllBytes(shotPath, new byte[] { 0, 0, 0, 0x18 });
            File.SetLastWriteTimeUtc(shotPath, t0.AddSeconds(30));
        }
        var finalMp4 = Path.Combine(root, $"{testId}.mp4");
        File.WriteAllBytes(finalMp4, new byte[] { 0, 0, 0, 0x18 });
        File.SetLastWriteTimeUtc(finalMp4, t0.AddMinutes(1));
        return (root, voiceDir, shotsDir, finalMp4);
    }

    /// <summary>
    /// Write a canonical 22 050 Hz mono 16-bit PCM RIFF/WAVE file at a single
    /// frequency. Used to drive the F0 classifier with deterministic input.
    /// </summary>
    private static string WriteSineWav(double freqHz, double durationSec, double amplitude = 0.6)
    {
        var sampleCount = (int)(durationSec * SampleRate);
        var samples = new short[sampleCount];
        var twoPiF = 2.0 * Math.PI * freqHz;
        for (int i = 0; i < sampleCount; i++)
        {
            var v = Math.Sin(twoPiF * i / SampleRate) * amplitude * short.MaxValue;
            samples[i] = (short)Math.Clamp(v, short.MinValue, short.MaxValue);
        }

        var path = Path.Combine(Path.GetTempPath(), $"sine-{Guid.NewGuid():N}.wav");
        var dataBytes = sampleCount * 2;
        using var fs = File.Create(path);
        Span<byte> buf = stackalloc byte[44];
        // RIFF header
        buf[0] = (byte)'R'; buf[1] = (byte)'I'; buf[2] = (byte)'F'; buf[3] = (byte)'F';
        BinaryPrimitives.WriteUInt32LittleEndian(buf[4..],  (uint)(36 + dataBytes));
        buf[8] = (byte)'W'; buf[9] = (byte)'A'; buf[10] = (byte)'V'; buf[11] = (byte)'E';
        // fmt chunk
        buf[12] = (byte)'f'; buf[13] = (byte)'m'; buf[14] = (byte)'t'; buf[15] = (byte)' ';
        BinaryPrimitives.WriteUInt32LittleEndian(buf[16..], 16);    // PCM chunk size
        BinaryPrimitives.WriteInt16LittleEndian (buf[20..], 1);     // audioFormat = PCM
        BinaryPrimitives.WriteInt16LittleEndian (buf[22..], 1);     // channels
        BinaryPrimitives.WriteUInt32LittleEndian(buf[24..], SampleRate);
        BinaryPrimitives.WriteUInt32LittleEndian(buf[28..], (uint)(SampleRate * 2)); // byteRate
        BinaryPrimitives.WriteInt16LittleEndian (buf[32..], 2);     // blockAlign
        BinaryPrimitives.WriteInt16LittleEndian (buf[34..], 16);    // bitsPerSample
        // data chunk
        buf[36] = (byte)'d'; buf[37] = (byte)'a'; buf[38] = (byte)'t'; buf[39] = (byte)'a';
        BinaryPrimitives.WriteUInt32LittleEndian(buf[40..], (uint)dataBytes);
        fs.Write(buf);
        var sampleBytes = new byte[dataBytes];
        for (int i = 0; i < sampleCount; i++)
            BinaryPrimitives.WriteInt16LittleEndian(sampleBytes.AsSpan(i * 2, 2), samples[i]);
        fs.Write(sampleBytes);
        return path;
    }
}
