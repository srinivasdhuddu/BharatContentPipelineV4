// Bharat Cinema OS · Stage-1 Development · E0.5.S3 — AudioQualityProbe.
//
// Pure-static EBU R128 probe for the four audio axes declared in S1.
// Probe consumes a sealed <see cref="AudioFrameStats"/> input record so
// unit tests run deterministically without ffmpeg; the live
// `ebur128`/`astats`/`silencedetect` extractor lands in S6 behind
// RUN_SELFCERT_AUDIO_LIVE=1.
//
// Charter rules: §5 reason-trace, §6 sealed records primary-ctor only,
// §7 stateless pure-static, §12 honest scope (voiceVsMusic Skipped by
// default until classifier ships).

using System;
using System.Collections.Immutable;
using System.Globalization;

namespace SharedLibrary.Intelligence.Lab.SelfCert;

/// <summary>
/// Pure-static probe that emits the four audio-axis verdicts in
/// declaration order: lufs, truePeak, silenceRatio, voiceVsMusic.
/// </summary>
public static class AudioQualityProbe
{
    /// <summary>Reason-trace namespace per Charter §5.</summary>
    public const string Ns = "cinema.dev.selfcert.audio";

    /// <summary>Sentinel emitted when LUFS lies outside the tolerance window.</summary>
    public const string LufsOutOfWindow = "lufs-out-of-window";

    /// <summary>Sentinel emitted when true peak overshoots the ceiling.</summary>
    public const string TruePeakOvershoot = "true-peak-overshoot";

    /// <summary>Sentinel emitted when the clip is essentially silent.</summary>
    public const string DeadAirRejected = "dead-air-rejected";

    public static ImmutableArray<SelfCertVerdict> Analyze(
        AudioFrameStats stats,
        AudioQualityThresholds thresholds)
    {
        ArgumentNullException.ThrowIfNull(stats);
        ArgumentNullException.ThrowIfNull(thresholds);

        var b = ImmutableArray.CreateBuilder<SelfCertVerdict>(initialCapacity: 4);
        b.Add(Lufs(stats, thresholds));
        b.Add(TruePeak(stats, thresholds));
        b.Add(Silence(stats, thresholds));
        b.Add(VoiceVsMusic(stats, thresholds));
        return b.MoveToImmutable();
    }

    // ---------------------------------------------------------------
    // audio.lufs
    // Hard window check + score = 1 - diff/tolerance inside window.
    // ---------------------------------------------------------------
    private static SelfCertVerdict Lufs(AudioFrameStats s, AudioQualityThresholds t)
    {
        var tolerance = Math.Max(t.LufsToleranceLufs, double.Epsilon);
        var diff = Math.Abs(s.IntegratedLufs - t.LufsTargetLufs);
        var inWindow = diff <= tolerance;
        var score = inWindow ? Math.Clamp(1.0 - diff / tolerance, 0.0, 1.0) : 0.0;
        var pass = inWindow && score >= t.LufsMinScore;
        var verdict = pass ? SelfCertAxis.VerdictPass : SelfCertAxis.VerdictFail;
        var detail = $"score={F(score)}|threshold={F(t.LufsMinScore)}"
                   + $"|lufs={F(s.IntegratedLufs)}|target={F(t.LufsTargetLufs)}"
                   + $"|tolerance={F(tolerance)}";
        if (!pass) detail += "|" + LufsOutOfWindow;
        return Make(SelfCertAxis.AudioLufs, score, t.LufsMinScore, verdict, detail);
    }

    // ---------------------------------------------------------------
    // audio.truePeak
    // Pass iff peak <= ceiling. score = 1 - overshoot/3dB.
    // ---------------------------------------------------------------
    private static SelfCertVerdict TruePeak(AudioFrameStats s, AudioQualityThresholds t)
    {
        var overshoot = Math.Max(s.TruePeakDbTp - t.TruePeakCeilingDbTp, 0.0);
        var score = Math.Clamp(1.0 - overshoot / 3.0, 0.0, 1.0);
        var pass = score >= t.TruePeakMinScore;
        var verdict = pass ? SelfCertAxis.VerdictPass : SelfCertAxis.VerdictFail;
        var detail = $"score={F(score)}|threshold={F(t.TruePeakMinScore)}"
                   + $"|truePeakDbTp={F(s.TruePeakDbTp)}|ceilingDbTp={F(t.TruePeakCeilingDbTp)}"
                   + $"|overshootDb={F(overshoot)}";
        if (!pass) detail += "|" + TruePeakOvershoot;
        return Make(SelfCertAxis.AudioTruePeak, score, t.TruePeakMinScore, verdict, detail);
    }

    // ---------------------------------------------------------------
    // audio.silenceRatio
    // score = 1 - silenceRatio. Verdict threshold = 1 - max.
    // ---------------------------------------------------------------
    private static SelfCertVerdict Silence(AudioFrameStats s, AudioQualityThresholds t)
    {
        var silence = Math.Clamp(s.SilenceRatio, 0.0, 1.0);
        var score = 1.0 - silence;
        var threshold = 1.0 - Math.Clamp(t.SilenceRatioMaxFraction, 0.0, 1.0);
        var pass = score >= threshold;
        var verdict = pass ? SelfCertAxis.VerdictPass : SelfCertAxis.VerdictFail;
        var detail = $"score={F(score)}|threshold={F(threshold)}|silenceRatio={F(silence)}";
        // dead-air sentinel: silence >= 90% means the clip is effectively silent.
        if (!pass && silence >= 0.9) detail += "|" + DeadAirRejected;
        return Make(SelfCertAxis.AudioSilenceRatio, score, threshold, verdict, detail);
    }

    // ---------------------------------------------------------------
    // audio.voiceVsMusic
    // Skipped when threshold == 0; else score = voiceFraction.
    // ---------------------------------------------------------------
    private static SelfCertVerdict VoiceVsMusic(AudioFrameStats s, AudioQualityThresholds t)
    {
        if (t.VoiceVsMusicMinFraction <= 0.0)
        {
            var detailSkip = $"threshold={F(t.VoiceVsMusicMinFraction)}"
                           + $"|voiceFraction={F(s.VoiceFraction)}"
                           + "|skipped=no-voice-requirement";
            return Make(SelfCertAxis.AudioVoiceVsMusic, double.NaN,
                        t.VoiceVsMusicMinFraction, SelfCertAxis.VerdictSkipped, detailSkip);
        }

        var score = Math.Clamp(s.VoiceFraction, 0.0, 1.0);
        var pass = score >= t.VoiceVsMusicMinFraction;
        var verdict = pass ? SelfCertAxis.VerdictPass : SelfCertAxis.VerdictFail;
        var detail = $"score={F(score)}|threshold={F(t.VoiceVsMusicMinFraction)}"
                   + $"|voiceFraction={F(s.VoiceFraction)}";
        return Make(SelfCertAxis.AudioVoiceVsMusic, score, t.VoiceVsMusicMinFraction, verdict, detail);
    }

    private static SelfCertVerdict Make(
        string axis, double score, double threshold, string verdict, string detail)
        => new(axis, score, threshold, verdict, $"{Ns}|axis={axis}|{detail}");

    private static string F(double v)
        => v.ToString("0.000000", CultureInfo.InvariantCulture);
}
