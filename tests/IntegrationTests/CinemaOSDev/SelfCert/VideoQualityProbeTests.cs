// Bharat Cinema OS · Stage-1 Development · E0.5.S2 tests — VideoQualityProbe.
//
// Covers all five video axes + frozen-gradient sentinel + short-clip
// scenePacing skip + no-face-requirement facePresence skip + null-arg
// guard + deterministic re-run byte-equality.

using System;
using System.Collections.Immutable;
using System.Linq;
using SharedLibrary.Intelligence.Lab.SelfCert;

namespace IntegrationTests.CinemaOSDev.SelfCert;

[Trait("Phase", "Dev-S2")]
public sealed class VideoQualityProbeTests
{
    // Healthy Tier-A clip: enough motion, balanced luma, no frozen runs,
    // long enough that scenePacing is evaluated (>= 5s).
    private static VideoFrameStats Healthy(double durationSeconds = 6.0) => new(
        FrameCount:           144,
        DurationSeconds:      durationSeconds,
        MeanPixelDelta:       0.08,   // -> motion score 0.8
        MaxFrozenRunFraction: 0.02,   // -> frozenFrame score 0.98
        SceneCutCount:        3,      // -> 0.5 cuts/sec
        MeanLuma:             0.55,   // -> exposure score 0.9
        FaceFrameCount:       0);

    // Stats that mirror the D6 t02_devotional.mp4 procedural-gradient
    // placeholder: long static cross-fade, ~zero pixel delta, nearly
    // every frame is frozen, no scene cuts, slightly washed-out luma.
    private static VideoFrameStats FrozenGradient() => new(
        FrameCount:           72,
        DurationSeconds:      3.0,
        MeanPixelDelta:       0.0005, // -> motion score 0.005 -> FAIL
        MaxFrozenRunFraction: 0.65,
        SceneCutCount:        0,
        MeanLuma:             0.62,
        FaceFrameCount:       0);

    private static SelfCertVerdict Axis(ImmutableArray<SelfCertVerdict> v, string axis)
        => v.Single(x => x.Axis == axis);

    [Fact]
    public void Analyze_Returns_Five_Verdicts_In_Canonical_Order()
    {
        var v = VideoQualityProbe.Analyze(Healthy(), VideoQualityThresholds.Default);

        Assert.Equal(5, v.Length);
        Assert.Equal(SelfCertAxis.VideoMotionEnergy, v[0].Axis);
        Assert.Equal(SelfCertAxis.VideoFrozenFrame,  v[1].Axis);
        Assert.Equal(SelfCertAxis.VideoScenePacing,  v[2].Axis);
        Assert.Equal(SelfCertAxis.VideoExposure,     v[3].Axis);
        Assert.Equal(SelfCertAxis.VideoFacePresence, v[4].Axis);
    }

    [Fact]
    public void Healthy_Clip_Passes_Motion_Frozen_Exposure()
    {
        var v = VideoQualityProbe.Analyze(Healthy(), VideoQualityThresholds.Default);

        Assert.Equal(SelfCertAxis.VerdictPass, Axis(v, SelfCertAxis.VideoMotionEnergy).Verdict);
        Assert.Equal(SelfCertAxis.VerdictPass, Axis(v, SelfCertAxis.VideoFrozenFrame).Verdict);
        Assert.Equal(SelfCertAxis.VerdictPass, Axis(v, SelfCertAxis.VideoExposure).Verdict);
    }

    [Fact]
    public void Frozen_Gradient_Fails_MotionEnergy_With_Sentinel()
    {
        var v = VideoQualityProbe.Analyze(FrozenGradient(), VideoQualityThresholds.Default);
        var motion = Axis(v, SelfCertAxis.VideoMotionEnergy);

        Assert.Equal(SelfCertAxis.VerdictFail, motion.Verdict);
        Assert.Contains(VideoQualityProbe.FrozenGradientRejected, motion.Reason);
    }

    [Fact]
    public void Frozen_Gradient_Also_Fails_FrozenFrame_Axis()
    {
        var v = VideoQualityProbe.Analyze(FrozenGradient(), VideoQualityThresholds.Default);
        var frozen = Axis(v, SelfCertAxis.VideoFrozenFrame);

        Assert.Equal(SelfCertAxis.VerdictFail, frozen.Verdict);
        Assert.True(frozen.Score < frozen.Threshold);
    }

    [Fact]
    public void Reason_Always_Echoes_Probe_Ns_And_Axis()
    {
        var v = VideoQualityProbe.Analyze(Healthy(), VideoQualityThresholds.Default);

        foreach (var verdict in v)
        {
            Assert.Contains(VideoQualityProbe.Ns, verdict.Reason);
            Assert.Contains($"axis={verdict.Axis}", verdict.Reason);
        }
    }

    [Fact]
    public void Short_Clip_Skips_ScenePacing()
    {
        var v = VideoQualityProbe.Analyze(Healthy(durationSeconds: 2.0),
                                          VideoQualityThresholds.Default);
        var pacing = Axis(v, SelfCertAxis.VideoScenePacing);

        Assert.Equal(SelfCertAxis.VerdictSkipped, pacing.Verdict);
        Assert.Contains("skipped=short-clip", pacing.Reason);
    }

    [Fact]
    public void Long_Clip_Evaluates_ScenePacing()
    {
        var v = VideoQualityProbe.Analyze(Healthy(durationSeconds: 30.0),
                                          VideoQualityThresholds.Default);
        var pacing = Axis(v, SelfCertAxis.VideoScenePacing);

        Assert.NotEqual(SelfCertAxis.VerdictSkipped, pacing.Verdict);
    }

    [Fact]
    public void Black_Frame_Fails_Exposure()
    {
        var stats = Healthy() with { MeanLuma = 0.02 };
        var v = VideoQualityProbe.Analyze(stats, VideoQualityThresholds.Default);
        var exposure = Axis(v, SelfCertAxis.VideoExposure);

        Assert.Equal(SelfCertAxis.VerdictFail, exposure.Verdict);
    }

    [Fact]
    public void Blown_White_Frame_Fails_Exposure()
    {
        var stats = Healthy() with { MeanLuma = 0.98 };
        var v = VideoQualityProbe.Analyze(stats, VideoQualityThresholds.Default);
        var exposure = Axis(v, SelfCertAxis.VideoExposure);

        Assert.Equal(SelfCertAxis.VerdictFail, exposure.Verdict);
    }

    [Fact]
    public void Default_Thresholds_Skip_FacePresence()
    {
        var v = VideoQualityProbe.Analyze(Healthy(), VideoQualityThresholds.Default);
        var face = Axis(v, SelfCertAxis.VideoFacePresence);

        Assert.Equal(SelfCertAxis.VerdictSkipped, face.Verdict);
        Assert.Contains("skipped=no-face-requirement", face.Reason);
    }

    [Fact]
    public void Required_FacePresence_Passes_When_Detection_Sufficient()
    {
        var stats = Healthy() with { FrameCount = 100, FaceFrameCount = 90 };
        var thresholds = VideoQualityThresholds.Default with { FacePresenceMinFraction = 0.8 };
        var v = VideoQualityProbe.Analyze(stats, thresholds);
        var face = Axis(v, SelfCertAxis.VideoFacePresence);

        Assert.Equal(SelfCertAxis.VerdictPass, face.Verdict);
    }

    [Fact]
    public void Required_FacePresence_Fails_When_Detection_Insufficient()
    {
        var stats = Healthy() with { FrameCount = 100, FaceFrameCount = 5 };
        var thresholds = VideoQualityThresholds.Default with { FacePresenceMinFraction = 0.8 };
        var v = VideoQualityProbe.Analyze(stats, thresholds);
        var face = Axis(v, SelfCertAxis.VideoFacePresence);

        Assert.Equal(SelfCertAxis.VerdictFail, face.Verdict);
    }

    [Fact]
    public void Null_Stats_Throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => VideoQualityProbe.Analyze(null!, VideoQualityThresholds.Default));
    }

    [Fact]
    public void Null_Thresholds_Throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => VideoQualityProbe.Analyze(Healthy(), null!));
    }

    [Fact]
    public void Probe_Is_Deterministic_Across_Runs()
    {
        var a = VideoQualityProbe.Analyze(Healthy(), VideoQualityThresholds.Default);
        var b = VideoQualityProbe.Analyze(Healthy(), VideoQualityThresholds.Default);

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

    [Fact]
    public void Frozen_Gradient_Aggregate_Has_Two_Fail_Axes()
    {
        // S5 will RegenAxis on motionEnergy specifically. This test just
        // verifies the probe surface — motion + frozenFrame both fail
        // for the D6 t02 placeholder, the rest skip or pass.
        var v = VideoQualityProbe.Analyze(FrozenGradient(), VideoQualityThresholds.Default);
        var fails = v.Count(x => x.Verdict == SelfCertAxis.VerdictFail);

        Assert.Equal(2, fails);
        Assert.Equal(SelfCertAxis.VerdictFail, Axis(v, SelfCertAxis.VideoMotionEnergy).Verdict);
        Assert.Equal(SelfCertAxis.VerdictFail, Axis(v, SelfCertAxis.VideoFrozenFrame).Verdict);
    }
}
