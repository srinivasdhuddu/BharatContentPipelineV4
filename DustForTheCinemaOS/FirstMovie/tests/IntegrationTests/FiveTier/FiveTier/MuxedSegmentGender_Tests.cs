// Bharat Five-Tier Local Cinematic Epic — V3.1 R04b/R05 tests.
//
// Verifies the truly-end-to-end audit primitives:
//   * R04b MuxedSegmentGender — synthesizes a fake 2-beat "final mp4" by
//     muxing a male-pitch sine onto a black-frame video, then asserts the
//     audit Fails when the speaker map says the slot should have been
//     female (i.e. the orchestrator muxed wrong audio into beat 0). The
//     correct mapping passes.
//   * R05 PlanCoverage — sum of beat durations differing from actual mp4
//     duration by more than the ±4 s tolerance Fails.
//
// Skips gracefully if ffmpeg is not available (matches the audit's own
// degrade-to-warning contract on CI without ffmpeg).

using System.Buffers.Binary;
using System.Diagnostics;

namespace IntegrationTests.FiveTier;

[Trait("Tier", "B")]
[Trait("Component", "EditorAgent")]
[Trait("Rule", "R04b")]
public sealed class MuxedSegmentGender_Tests
{
    private const int SampleRate = 22050;

    [Fact(DisplayName = "R04b MuxedSegmentGender — wrong speaker slot Fails the audit")]
    public void R04b_WrongSlot_Fails()
    {
        if (!HasFfmpeg(out var ffmpeg))
            return; // local degrade — matches the audit's own ffmpeg-absent contract

        // The exact regression class R04b is built for: source voice wavs
        // are correct (female narrator), but the orchestrator muxed a male
        // sine into the final mp4. R04 alone passes (wavs are right),
        // R03 alone passes (timestamps are fresh), R04b is the only gate
        // that catches it.
        var (root, _) = StageMuxedMp4("t",
            voiceWavHz: 210.0,    // female pitch in voice/*.wav (R04 passes against narrator=Female)
            muxedHz:    120.0,    // male pitch actually muxed into the mp4
            durationSec: 4.0, ffmpeg);
        try
        {
            var beatDurations = new[] { 2.0, 2.0 };
            var report = EditorAgent.PostRenderAudit(
                "t", beatCount: 2, hostOutputRoot: root,
                beatSpeaker:        _ => "narrator", // mapped to Female
                beatDurationsSec:   beatDurations,
                actualDurationSec:  4.0);

            report.Pass.Should().BeFalse(report.ToHumanString());
            report.Findings.Should().Contain(f =>
                f.Rule == "R04b MuxedSegmentGender" &&
                f.Severity == EditorSeverity.Fail);
        }
        finally { TryDelete(root); }
    }

    [Fact(DisplayName = "R04b MuxedSegmentGender — correct speaker slot passes")]
    public void R04b_CorrectSlot_Passes()
    {
        if (!HasFfmpeg(out var ffmpeg))
            return;

        // Source wavs and muxed audio both male, mapping says arjuna=Male.
        var (root, _) = StageMuxedMp4("t",
            voiceWavHz: 120.0, muxedHz: 120.0, durationSec: 4.0, ffmpeg);
        try
        {
            var beatDurations = new[] { 2.0, 2.0 };
            var report = EditorAgent.PostRenderAudit(
                "t", beatCount: 2, hostOutputRoot: root,
                beatSpeaker:        _ => "arjuna",
                beatDurationsSec:   beatDurations,
                actualDurationSec:  4.0);

            report.Pass.Should().BeTrue(report.ToHumanString());
            report.Findings.Should().NotContain(f =>
                f.Rule == "R04b MuxedSegmentGender" && f.Severity == EditorSeverity.Fail);
        }
        finally { TryDelete(root); }
    }

    [Fact(DisplayName = "R05 PlanCoverage — duration mismatch beyond ±4s Fails")]
    public void R05_DurationMismatch_Fails()
    {
        // Stage just the disk tree; R05 doesn't need ffmpeg, just durations.
        var root = Path.Combine(Path.GetTempPath(), "bharat-r05-tests", Guid.NewGuid().ToString("N"));
        StageMinimalDiskTree(root, "t", beatCount: 2);
        try
        {
            var report = EditorAgent.PostRenderAudit(
                "t", beatCount: 2, hostOutputRoot: root,
                beatSpeaker: null, // skip R04/R04b
                beatDurationsSec: new[] { 5.0, 5.0 },
                actualDurationSec: 30.0); // 20 s gap → must Fail

            report.Pass.Should().BeFalse(report.ToHumanString());
            report.Findings.Should().Contain(f =>
                f.Rule == "R05 PlanCoverage" && f.Severity == EditorSeverity.Fail);
        }
        finally { TryDelete(root); }
    }

    [Fact(DisplayName = "R05 PlanCoverage — duration within ±4s tolerance passes")]
    public void R05_DurationWithinTolerance_Passes()
    {
        var root = Path.Combine(Path.GetTempPath(), "bharat-r05-tests", Guid.NewGuid().ToString("N"));
        StageMinimalDiskTree(root, "t", beatCount: 2);
        try
        {
            var report = EditorAgent.PostRenderAudit(
                "t", beatCount: 2, hostOutputRoot: root,
                beatSpeaker: null,
                beatDurationsSec: new[] { 5.0, 5.0 },
                actualDurationSec: 12.5); // 2.5s diff → within tolerance

            report.Pass.Should().BeTrue(report.ToHumanString());
            report.Findings.Should().NotContain(f => f.Rule == "R05 PlanCoverage");
        }
        finally { TryDelete(root); }
    }

    // ---------- helpers --------------------------------------------------

    /// <summary>Build a minimal disk tree (voice/, shots/, final mp4) so R03 passes.</summary>
    private static void StageMinimalDiskTree(string root, string testId, int beatCount, double voiceWavHz = 120.0)
    {
        var voiceDir = Path.Combine(root, "voice");
        var shotsDir = Path.Combine(root, "shots");
        Directory.CreateDirectory(voiceDir);
        Directory.CreateDirectory(shotsDir);
        var t0 = DateTime.UtcNow.AddMinutes(-5);
        for (int i = 1; i <= beatCount; i++)
        {
            var wav = Path.Combine(voiceDir, $"{testId}_b{i:D2}.wav");
            File.Copy(WriteSineWav(voiceWavHz, 2.0), wav, overwrite: true);
            File.SetLastWriteTimeUtc(wav, t0);
            var shot = Path.Combine(shotsDir, $"{testId}_b{i:D2}.mp4");
            File.WriteAllBytes(shot, new byte[] { 0 });
            File.SetLastWriteTimeUtc(shot, t0.AddSeconds(30));
        }
        var finalMp4 = Path.Combine(root, $"{testId}.mp4");
        File.WriteAllBytes(finalMp4, new byte[] { 0 });
        File.SetLastWriteTimeUtc(finalMp4, t0.AddMinutes(1));
    }

    /// <summary>
    /// Build a real mp4 with a single audio track of <paramref name="muxedHz"/>
    /// pitch, plus matching voice/*.wav files at <paramref name="voiceWavHz"/>
    /// (decoupled so R04 can pass while R04b Fails — the exact wrong-slot
    /// regression class).
    /// </summary>
    private static (string Root, string FinalMp4) StageMuxedMp4(
        string testId, double voiceWavHz, double muxedHz, double durationSec, string ffmpeg)
    {
        var root = Path.Combine(Path.GetTempPath(), "bharat-r04b-tests", Guid.NewGuid().ToString("N"));
        StageMinimalDiskTree(root, testId, beatCount: 2, voiceWavHz: voiceWavHz);

        var sineWav = WriteSineWav(muxedHz, durationSec);
        var finalMp4 = Path.Combine(root, $"{testId}.mp4");
        File.Delete(finalMp4);
        // Black 64x64 video + the sine wav, muxed to mp4. Single keyframe
        // every second so -ss seek is accurate enough for our 200ms-trimmed
        // beat slices.
        var args =
            $"-hide_banner -loglevel error -y " +
            $"-f lavfi -i color=c=black:s=64x64:r=10:d={durationSec.ToString(System.Globalization.CultureInfo.InvariantCulture)} " +
            $"-i \"{sineWav}\" " +
            $"-c:v libx264 -pix_fmt yuv420p -g 10 -shortest " +
            $"-c:a aac -b:a 128k " +
            $"\"{finalMp4}\"";
        var psi = new ProcessStartInfo(ffmpeg, args)
        {
            UseShellExecute = false,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            CreateNoWindow = true,
        };
        using var p = Process.Start(psi)!;
        var stderr = p.StandardError.ReadToEnd();
        p.WaitForExit();
        if (p.ExitCode != 0 || !File.Exists(finalMp4))
            throw new InvalidOperationException($"ffmpeg mux failed (exit {p.ExitCode}): {stderr}");

        // Touch final mp4 last so R03 freshness passes (final ≥ all shots).
        File.SetLastWriteTimeUtc(finalMp4, DateTime.UtcNow);
        try { File.Delete(sineWav); } catch { /* ignore */ }
        return (root, finalMp4);
    }

    private static bool HasFfmpeg(out string path)
    {
        var fromEnv = Environment.GetEnvironmentVariable("FFMPEG_PATH");
        if (!string.IsNullOrWhiteSpace(fromEnv) && File.Exists(fromEnv)) { path = fromEnv; return true; }
        const string winDefault = @"C:\ffmpeg\ffmpeg-8.1-full_build\bin\ffmpeg.exe";
        if (OperatingSystem.IsWindows() && File.Exists(winDefault)) { path = winDefault; return true; }
        path = string.Empty;
        return false;
    }

    private static void TryDelete(string root)
    {
        try { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
        catch { /* best-effort */ }
    }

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
        buf[0] = (byte)'R'; buf[1] = (byte)'I'; buf[2] = (byte)'F'; buf[3] = (byte)'F';
        BinaryPrimitives.WriteUInt32LittleEndian(buf[4..],  (uint)(36 + dataBytes));
        buf[8] = (byte)'W'; buf[9] = (byte)'A'; buf[10] = (byte)'V'; buf[11] = (byte)'E';
        buf[12] = (byte)'f'; buf[13] = (byte)'m'; buf[14] = (byte)'t'; buf[15] = (byte)' ';
        BinaryPrimitives.WriteUInt32LittleEndian(buf[16..], 16);
        BinaryPrimitives.WriteInt16LittleEndian (buf[20..], 1);
        BinaryPrimitives.WriteInt16LittleEndian (buf[22..], 1);
        BinaryPrimitives.WriteUInt32LittleEndian(buf[24..], SampleRate);
        BinaryPrimitives.WriteUInt32LittleEndian(buf[28..], (uint)(SampleRate * 2));
        BinaryPrimitives.WriteInt16LittleEndian (buf[32..], 2);
        BinaryPrimitives.WriteInt16LittleEndian (buf[34..], 16);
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
