// Bharat Cinema OS · Stage-1 Development · E0.5.S2 — VideoQualityProbe.
//
// Pure-static perception probe for the five video axes:
//   video.motionEnergy / .frozenFrame / .scenePacing / .exposure / .facePresence.
//
// The probe is deterministic and ffmpeg-free: it consumes
// pre-extracted <see cref="VideoFrameStats"/> and emits one
// <see cref="SelfCertVerdict"/> per axis in the canonical order
// declared in <see cref="SelfCertAxis"/>. Real frame extraction
// (ffmpeg + OpenCV/ONNX face detector) lives in the S6 extractor
// behind <c>RUN_SELFCERT_FACE=1</c>.
//
// Charter rules honoured:
//   #5 reason-trace: every verdict's Reason begins with the probe Ns.
//   #6 sealed record consumers; pure-static probe class.
//   #7 stateless: no fields, no allocations beyond the verdict array.
//   #12 honest scope: facePresence defaults to Skipped until E19
//                     Casting Director writes the real bindings.

using System;
using System.Collections.Immutable;

namespace SharedLibrary.Intelligence.Lab.SelfCert;

/// <summary>
/// Pure-static probe that emits the five video-axis verdicts.
///
/// Given a <see cref="VideoFrameStats"/> and a
/// <see cref="VideoQualityThresholds"/>, <see cref="Analyze"/> returns
/// exactly five verdicts in this order:
/// motionEnergy, frozenFrame, scenePacing, exposure, facePresence.
/// </summary>
public static class VideoQualityProbe
{
    /// <summary>
    /// Reason-trace namespace per Charter §5. Echoed in every Reason
    /// string the probe emits, so a sealed receipt's PerAxis trace is
    /// always attributable to this probe in canonical-JSON form.
    /// </summary>
    public const string Ns = "cinema.dev.selfcert.video";

    /// <summary>
    /// Sentinel detail tag emitted on motionEnergy fail. The S6 D6.real
    /// re-seal asserts the procedural-gradient placeholder mp4 lands
    /// here, closing the operator-zero screenshot bug class.
    /// </summary>
    public const string FrozenGradientRejected = "frozen-gradient-rejected";

    /// <summary>
    /// Analyse one clip's frame statistics against the supplied
    /// thresholds. Returns five verdicts in declaration order; the
    /// aggregator (S5) is the only thing allowed to combine them.
    /// </summary>
    public static ImmutableArray<SelfCertVerdict> Analyze(
        VideoFrameStats stats,
        VideoQualityThresholds thresholds)
    {
        ArgumentNullException.ThrowIfNull(stats);
        ArgumentNullException.ThrowIfNull(thresholds);

        var b = ImmutableArray.CreateBuilder<SelfCertVerdict>(initialCapacity: 5);
        b.Add(MotionEnergy(stats, thresholds));
        b.Add(FrozenFrame(stats, thresholds));
        b.Add(ScenePacing(stats, thresholds));
        b.Add(Exposure(stats, thresholds));
        b.Add(FacePresence(stats, thresholds));
        return b.MoveToImmutable();
    }

    // ---------------------------------------------------------------
    // motionEnergy
    // score = clamp(meanPixelDelta * 10, 0, 1).
    // FAIL  → reason carries the FrozenGradientRejected sentinel.
    // ---------------------------------------------------------------
    private static SelfCertVerdict MotionEnergy(
        VideoFrameStats s,
        VideoQualityThresholds t)
    {
        var clamped = Math.Clamp(s.MeanPixelDelta * 10.0, 0.0, 1.0);
        var pass = clamped >= t.MotionEnergyMin;
        var verdict = pass ? SelfCertAxis.VerdictPass : SelfCertAxis.VerdictFail;
        var detail = pass
            ? Detail("score", clamped, "threshold", t.MotionEnergyMin, "meanDelta", s.MeanPixelDelta)
            : Detail("score", clamped, "threshold", t.MotionEnergyMin, "meanDelta", s.MeanPixelDelta)
              + "|" + FrozenGradientRejected;
        return Make(SelfCertAxis.VideoMotionEnergy, clamped, t.MotionEnergyMin, verdict, detail);
    }

    // ---------------------------------------------------------------
    // frozenFrame
    // score = 1 - maxFrozenRunFraction.
    // threshold encoded on the verdict = 1 - t.FrozenFrameMaxFraction
    // so the verdict-level invariant "Pass iff score >= threshold" holds.
    // ---------------------------------------------------------------
    private static SelfCertVerdict FrozenFrame(
        VideoFrameStats s,
        VideoQualityThresholds t)
    {
        var clampedFraction = Math.Clamp(s.MaxFrozenRunFraction, 0.0, 1.0);
        var score = 1.0 - clampedFraction;
        var threshold = 1.0 - Math.Clamp(t.FrozenFrameMaxFraction, 0.0, 1.0);
        var pass = score >= threshold;
        var verdict = pass ? SelfCertAxis.VerdictPass : SelfCertAxis.VerdictFail;
        var detail = Detail("score", score, "threshold", threshold,
                            "frozenRunFraction", clampedFraction);
        return Make(SelfCertAxis.VideoFrozenFrame, score, threshold, verdict, detail);
    }

    // ---------------------------------------------------------------
    // scenePacing
    // Short clips (< ScenePacingShortClipSeconds) emit Skipped.
    // Else score = clamp(cuts/duration / 1.0, 0, 1).
    // ---------------------------------------------------------------
    private static SelfCertVerdict ScenePacing(
        VideoFrameStats s,
        VideoQualityThresholds t)
    {
        if (s.DurationSeconds < VideoQualityThresholds.ScenePacingShortClipSeconds)
        {
            var detailSkip = Detail("durationSeconds", s.DurationSeconds,
                                    "shortClipBoundary",
                                    VideoQualityThresholds.ScenePacingShortClipSeconds);
            return Make(SelfCertAxis.VideoScenePacing,
                        double.NaN, t.ScenePacingMinScore,
                        SelfCertAxis.VerdictSkipped,
                        detailSkip + "|skipped=short-clip");
        }

        var duration = Math.Max(s.DurationSeconds, double.Epsilon);
        var cutsPerSec = Math.Max(s.SceneCutCount, 0) / duration;
        var score = Math.Clamp(cutsPerSec, 0.0, 1.0);
        var pass = score >= t.ScenePacingMinScore;
        var verdict = pass ? SelfCertAxis.VerdictPass : SelfCertAxis.VerdictFail;
        var detail = Detail("score", score, "threshold", t.ScenePacingMinScore,
                            "cutsPerSec", cutsPerSec, "sceneCutCount", s.SceneCutCount);
        return Make(SelfCertAxis.VideoScenePacing, score, t.ScenePacingMinScore, verdict, detail);
    }

    // ---------------------------------------------------------------
    // exposure
    // score = 1 - 2 * |meanLuma - 0.5|, peaks at meanLuma = 0.5.
    // Hard-clamped to [0,1].
    // ---------------------------------------------------------------
    private static SelfCertVerdict Exposure(
        VideoFrameStats s,
        VideoQualityThresholds t)
    {
        var luma = Math.Clamp(s.MeanLuma, 0.0, 1.0);
        var score = Math.Clamp(1.0 - 2.0 * Math.Abs(luma - 0.5), 0.0, 1.0);
        var pass = score >= t.ExposureMinScore;
        var verdict = pass ? SelfCertAxis.VerdictPass : SelfCertAxis.VerdictFail;
        var detail = Detail("score", score, "threshold", t.ExposureMinScore,
                            "meanLuma", luma);
        return Make(SelfCertAxis.VideoExposure, score, t.ExposureMinScore, verdict, detail);
    }

    // ---------------------------------------------------------------
    // facePresence
    // Skipped when threshold == 0 (default; non-character stories).
    // Else score = faceFrameCount / frameCount.
    // ---------------------------------------------------------------
    private static SelfCertVerdict FacePresence(
        VideoFrameStats s,
        VideoQualityThresholds t)
    {
        if (t.FacePresenceMinFraction <= 0.0)
        {
            var detailSkip = Detail("threshold", t.FacePresenceMinFraction,
                                    "faceFrameCount", s.FaceFrameCount);
            return Make(SelfCertAxis.VideoFacePresence,
                        double.NaN, t.FacePresenceMinFraction,
                        SelfCertAxis.VerdictSkipped,
                        detailSkip + "|skipped=no-face-requirement");
        }

        var frames = Math.Max(s.FrameCount, 1);
        var fraction = (double)Math.Max(s.FaceFrameCount, 0) / frames;
        var score = Math.Clamp(fraction, 0.0, 1.0);
        var pass = score >= t.FacePresenceMinFraction;
        var verdict = pass ? SelfCertAxis.VerdictPass : SelfCertAxis.VerdictFail;
        var detail = Detail("score", score, "threshold", t.FacePresenceMinFraction,
                            "faceFrameCount", s.FaceFrameCount, "frameCount", frames);
        return Make(SelfCertAxis.VideoFacePresence, score, t.FacePresenceMinFraction, verdict, detail);
    }

    // ---------------------------------------------------------------
    // Helpers.
    // ---------------------------------------------------------------

    private static SelfCertVerdict Make(
        string axis, double score, double threshold, string verdict, string detail)
        => new(axis, score, threshold, verdict, $"{Ns}|axis={axis}|{detail}");

    private static string Detail(string k1, double v1, string k2, double v2)
        => $"{k1}={F(v1)}|{k2}={F(v2)}";

    private static string Detail(string k1, double v1, string k2, double v2, string k3, double v3)
        => $"{k1}={F(v1)}|{k2}={F(v2)}|{k3}={F(v3)}";

    private static string Detail(string k1, double v1, string k2, double v2, string k3, double v3, string k4, int v4)
        => $"{k1}={F(v1)}|{k2}={F(v2)}|{k3}={F(v3)}|{k4}={v4}";

    private static string Detail(string k1, double v1, string k2, double v2, string k3, double v3, string k4, int v4, string k5, int v5)
        => $"{k1}={F(v1)}|{k2}={F(v2)}|{k3}={F(v3)}|{k4}={v4}|{k5}={v5}";

    private static string Detail(string k1, double v1, string k2, int v2)
        => $"{k1}={F(v1)}|{k2}={v2}";

    /// <summary>Invariant-culture, 6-digit fixed-point — receipts are signed; locale must not leak.</summary>
    private static string F(double v)
        => v.ToString("0.000000", System.Globalization.CultureInfo.InvariantCulture);
}
