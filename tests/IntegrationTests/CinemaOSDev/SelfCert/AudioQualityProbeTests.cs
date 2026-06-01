// Bharat Cinema OS · Stage-1 Development · E0.5.S3 tests — AudioQualityProbe.

using System;
using System.Collections.Immutable;
using System.Linq;
using SharedLibrary.Intelligence.Lab.SelfCert;

namespace IntegrationTests.CinemaOSDev.SelfCert;

[Trait("Phase", "Dev-S3")]
public sealed class AudioQualityProbeTests
{
    // Healthy clip on streaming master: -14 LUFS, -3 dBTP, 5% silence, voice-heavy.
    private static AudioFrameStats Healthy() => new(
        DurationSeconds: 30.0,
        IntegratedLufs:  -14.0,
        TruePeakDbTp:     -3.0,
        SilenceRatio:     0.05,
        VoiceFraction:    0.85);

    // Dead-air clip: in the silence box.
    private static AudioFrameStats DeadAir() => new(
        DurationSeconds: 10.0,
        IntegratedLufs:  -70.0,
        TruePeakDbTp:    -40.0,
        SilenceRatio:     0.95,
        VoiceFraction:    0.0);

    private static SelfCertVerdict Axis(ImmutableArray<SelfCertVerdict> v, string axis)
        => v.Single(x => x.Axis == axis);

    [Fact]
    public void Analyze_Returns_Four_Verdicts_In_Canonical_Order()
    {
        var v = AudioQualityProbe.Analyze(Healthy(), AudioQualityThresholds.Default);

        Assert.Equal(4, v.Length);
        Assert.Equal(SelfCertAxis.AudioLufs,         v[0].Axis);
        Assert.Equal(SelfCertAxis.AudioTruePeak,     v[1].Axis);
        Assert.Equal(SelfCertAxis.AudioSilenceRatio, v[2].Axis);
        Assert.Equal(SelfCertAxis.AudioVoiceVsMusic, v[3].Axis);
    }

    [Fact]
    public void Healthy_Clip_Passes_Loud_Peak_Silence()
    {
        var v = AudioQualityProbe.Analyze(Healthy(), AudioQualityThresholds.Default);

        Assert.Equal(SelfCertAxis.VerdictPass, Axis(v, SelfCertAxis.AudioLufs).Verdict);
        Assert.Equal(SelfCertAxis.VerdictPass, Axis(v, SelfCertAxis.AudioTruePeak).Verdict);
        Assert.Equal(SelfCertAxis.VerdictPass, Axis(v, SelfCertAxis.AudioSilenceRatio).Verdict);
    }

    [Fact]
    public void OverLoud_LUFS_Fails_With_OutOfWindow_Sentinel()
    {
        var stats = Healthy() with { IntegratedLufs = -8.0 }; // 6 LUFS too hot
        var v = AudioQualityProbe.Analyze(stats, AudioQualityThresholds.Default);
        var lufs = Axis(v, SelfCertAxis.AudioLufs);

        Assert.Equal(SelfCertAxis.VerdictFail, lufs.Verdict);
        Assert.Contains(AudioQualityProbe.LufsOutOfWindow, lufs.Reason);
    }

    [Fact]
    public void TooQuiet_LUFS_Fails_With_OutOfWindow_Sentinel()
    {
        var stats = Healthy() with { IntegratedLufs = -24.0 }; // 10 LUFS too quiet
        var v = AudioQualityProbe.Analyze(stats, AudioQualityThresholds.Default);
        var lufs = Axis(v, SelfCertAxis.AudioLufs);

        Assert.Equal(SelfCertAxis.VerdictFail, lufs.Verdict);
        Assert.Contains(AudioQualityProbe.LufsOutOfWindow, lufs.Reason);
    }

    [Fact]
    public void TruePeak_Overshoot_Fails_With_Sentinel()
    {
        var stats = Healthy() with { TruePeakDbTp = 0.5 }; // 1.5 dB over ceiling
        var v = AudioQualityProbe.Analyze(stats, AudioQualityThresholds.Default);
        var peak = Axis(v, SelfCertAxis.AudioTruePeak);

        Assert.Equal(SelfCertAxis.VerdictFail, peak.Verdict);
        Assert.Contains(AudioQualityProbe.TruePeakOvershoot, peak.Reason);
    }

    [Fact]
    public void DeadAir_Fails_Silence_With_Sentinel()
    {
        var v = AudioQualityProbe.Analyze(DeadAir(), AudioQualityThresholds.Default);
        var silence = Axis(v, SelfCertAxis.AudioSilenceRatio);

        Assert.Equal(SelfCertAxis.VerdictFail, silence.Verdict);
        Assert.Contains(AudioQualityProbe.DeadAirRejected, silence.Reason);
    }

    [Fact]
    public void Moderate_Silence_Fails_Without_DeadAir_Sentinel()
    {
        var stats = Healthy() with { SilenceRatio = 0.3 }; // above 0.15 max but below 0.9
        var v = AudioQualityProbe.Analyze(stats, AudioQualityThresholds.Default);
        var silence = Axis(v, SelfCertAxis.AudioSilenceRatio);

        Assert.Equal(SelfCertAxis.VerdictFail, silence.Verdict);
        Assert.DoesNotContain(AudioQualityProbe.DeadAirRejected, silence.Reason);
    }

    [Fact]
    public void Default_Thresholds_Skip_VoiceVsMusic()
    {
        var v = AudioQualityProbe.Analyze(Healthy(), AudioQualityThresholds.Default);
        var voice = Axis(v, SelfCertAxis.AudioVoiceVsMusic);

        Assert.Equal(SelfCertAxis.VerdictSkipped, voice.Verdict);
        Assert.Contains("skipped=no-voice-requirement", voice.Reason);
    }

    [Fact]
    public void Required_Voice_Passes_When_Sufficient()
    {
        var t = AudioQualityThresholds.Default with { VoiceVsMusicMinFraction = 0.6 };
        var v = AudioQualityProbe.Analyze(Healthy(), t);
        var voice = Axis(v, SelfCertAxis.AudioVoiceVsMusic);

        Assert.Equal(SelfCertAxis.VerdictPass, voice.Verdict);
    }

    [Fact]
    public void Required_Voice_Fails_When_Music_Heavy()
    {
        var stats = Healthy() with { VoiceFraction = 0.1 };
        var t = AudioQualityThresholds.Default with { VoiceVsMusicMinFraction = 0.6 };
        var v = AudioQualityProbe.Analyze(stats, t);
        var voice = Axis(v, SelfCertAxis.AudioVoiceVsMusic);

        Assert.Equal(SelfCertAxis.VerdictFail, voice.Verdict);
    }

    [Fact]
    public void Broadcast_Target_Of_Minus23_Passes_With_Overridden_Threshold()
    {
        var stats = Healthy() with { IntegratedLufs = -23.0 };
        var t = AudioQualityThresholds.Default with { LufsTargetLufs = -23.0 };
        var v = AudioQualityProbe.Analyze(stats, t);

        Assert.Equal(SelfCertAxis.VerdictPass, Axis(v, SelfCertAxis.AudioLufs).Verdict);
    }

    [Fact]
    public void Reason_Always_Echoes_Probe_Ns_And_Axis()
    {
        var v = AudioQualityProbe.Analyze(Healthy(), AudioQualityThresholds.Default);

        foreach (var verdict in v)
        {
            Assert.Contains(AudioQualityProbe.Ns, verdict.Reason);
            Assert.Contains($"axis={verdict.Axis}", verdict.Reason);
        }
    }

    [Fact]
    public void Null_Stats_Throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => AudioQualityProbe.Analyze(null!, AudioQualityThresholds.Default));
    }

    [Fact]
    public void Null_Thresholds_Throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => AudioQualityProbe.Analyze(Healthy(), null!));
    }

    [Fact]
    public void Probe_Is_Deterministic_Across_Runs()
    {
        var a = AudioQualityProbe.Analyze(Healthy(), AudioQualityThresholds.Default);
        var b = AudioQualityProbe.Analyze(Healthy(), AudioQualityThresholds.Default);

        Assert.Equal(a.Length, b.Length);
        for (var i = 0; i < a.Length; i++)
        {
            Assert.Equal(a[i].Axis,      b[i].Axis);
            Assert.Equal(a[i].Score,     b[i].Score);
            Assert.Equal(a[i].Threshold, b[i].Threshold);
            Assert.Equal(a[i].Verdict,   b[i].Verdict);
            Assert.Equal(a[i].Reason,    b[i].Reason);
        }
    }
}
