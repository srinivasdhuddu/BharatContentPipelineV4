// Bharat Cinema OS · Stage-1 Development · E0.5.S4 tests — NarrativeQualityProbe.

using System;
using System.Collections.Immutable;
using System.Linq;
using SharedLibrary.Intelligence.Lab.SelfCert;

namespace IntegrationTests.CinemaOSDev.SelfCert;

[Trait("Phase", "Dev-S4")]
public sealed class NarrativeQualityProbeTests
{
    private static NarrativeFrameStats Healthy() => new(
        HookScore:        0.85,
        KeptPromiseScore: 0.75,
        BeatOnMusicScore: 0.80,
        ReflectiveScore:  0.70);

    private static NarrativeFrameStats AllNaN() => new(
        HookScore:        double.NaN,
        KeptPromiseScore: double.NaN,
        BeatOnMusicScore: double.NaN,
        ReflectiveScore:  double.NaN);

    private static SelfCertVerdict Axis(ImmutableArray<SelfCertVerdict> v, string axis)
        => v.Single(x => x.Axis == axis);

    [Fact]
    public void Analyze_Returns_Four_Verdicts_In_Canonical_Order()
    {
        var v = NarrativeQualityProbe.Analyze(Healthy(), NarrativeQualityThresholds.Default);

        Assert.Equal(4, v.Length);
        Assert.Equal(SelfCertAxis.NarrativeHook,        v[0].Axis);
        Assert.Equal(SelfCertAxis.NarrativeKeptPromise, v[1].Axis);
        Assert.Equal(SelfCertAxis.NarrativeBeatOnMusic, v[2].Axis);
        Assert.Equal(SelfCertAxis.NarrativeReflective,  v[3].Axis);
    }

    [Fact]
    public void Healthy_Stats_Pass_All_Axes()
    {
        var v = NarrativeQualityProbe.Analyze(Healthy(), NarrativeQualityThresholds.Default);
        Assert.All(v, x => Assert.Equal(SelfCertAxis.VerdictPass, x.Verdict));
    }

    [Fact]
    public void All_NaN_Skips_All_Axes_With_NoUpstream_Sentinel()
    {
        var v = NarrativeQualityProbe.Analyze(AllNaN(), NarrativeQualityThresholds.Default);

        Assert.All(v, x =>
        {
            Assert.Equal(SelfCertAxis.VerdictSkipped, x.Verdict);
            Assert.Contains(NarrativeQualityProbe.NoUpstreamData, x.Reason);
        });
    }

    [Fact]
    public void Weak_Hook_Fails_With_HookCollapse_Sentinel()
    {
        var stats = Healthy() with { HookScore = 0.2 };
        var v = NarrativeQualityProbe.Analyze(stats, NarrativeQualityThresholds.Default);
        var hook = Axis(v, SelfCertAxis.NarrativeHook);

        Assert.Equal(SelfCertAxis.VerdictFail, hook.Verdict);
        Assert.Contains(NarrativeQualityProbe.HookCollapse, hook.Reason);
    }

    [Fact]
    public void Broken_Promise_Fails_With_PromiseBroken_Sentinel()
    {
        var stats = Healthy() with { KeptPromiseScore = 0.1 };
        var v = NarrativeQualityProbe.Analyze(stats, NarrativeQualityThresholds.Default);
        var promise = Axis(v, SelfCertAxis.NarrativeKeptPromise);

        Assert.Equal(SelfCertAxis.VerdictFail, promise.Verdict);
        Assert.Contains(NarrativeQualityProbe.PromiseBroken, promise.Reason);
    }

    [Fact]
    public void Beat_Drift_Fails_With_BeatDrift_Sentinel()
    {
        var stats = Healthy() with { BeatOnMusicScore = 0.05 };
        var v = NarrativeQualityProbe.Analyze(stats, NarrativeQualityThresholds.Default);
        var beat = Axis(v, SelfCertAxis.NarrativeBeatOnMusic);

        Assert.Equal(SelfCertAxis.VerdictFail, beat.Verdict);
        Assert.Contains(NarrativeQualityProbe.BeatDrift, beat.Reason);
    }

    [Fact]
    public void Reflective_Incoherent_Fails_With_Sentinel()
    {
        var stats = Healthy() with { ReflectiveScore = 0.0 };
        var v = NarrativeQualityProbe.Analyze(stats, NarrativeQualityThresholds.Default);
        var reflective = Axis(v, SelfCertAxis.NarrativeReflective);

        Assert.Equal(SelfCertAxis.VerdictFail, reflective.Verdict);
        Assert.Contains(NarrativeQualityProbe.ReflectiveIncoherent, reflective.Reason);
    }

    [Fact]
    public void Partial_Upstream_Mixes_Skip_And_Pass()
    {
        // Hook unavailable yet but P0k axes are wired: 1 Skipped + 3 Pass.
        var stats = Healthy() with { HookScore = double.NaN };
        var v = NarrativeQualityProbe.Analyze(stats, NarrativeQualityThresholds.Default);

        Assert.Equal(SelfCertAxis.VerdictSkipped, Axis(v, SelfCertAxis.NarrativeHook).Verdict);
        Assert.Equal(SelfCertAxis.VerdictPass,    Axis(v, SelfCertAxis.NarrativeKeptPromise).Verdict);
        Assert.Equal(SelfCertAxis.VerdictPass,    Axis(v, SelfCertAxis.NarrativeBeatOnMusic).Verdict);
        Assert.Equal(SelfCertAxis.VerdictPass,    Axis(v, SelfCertAxis.NarrativeReflective).Verdict);
    }

    [Fact]
    public void Out_Of_Range_Scores_Are_Clamped()
    {
        var stats = new NarrativeFrameStats(1.5, -0.3, 2.0, -1.0);
        var v = NarrativeQualityProbe.Analyze(stats, NarrativeQualityThresholds.Default);

        Assert.Equal(1.0, Axis(v, SelfCertAxis.NarrativeHook).Score);
        Assert.Equal(0.0, Axis(v, SelfCertAxis.NarrativeKeptPromise).Score);
        Assert.Equal(1.0, Axis(v, SelfCertAxis.NarrativeBeatOnMusic).Score);
        Assert.Equal(0.0, Axis(v, SelfCertAxis.NarrativeReflective).Score);
    }

    [Fact]
    public void Reason_Always_Echoes_Probe_Ns_And_Axis()
    {
        var v = NarrativeQualityProbe.Analyze(Healthy(), NarrativeQualityThresholds.Default);

        foreach (var verdict in v)
        {
            Assert.Contains(NarrativeQualityProbe.Ns, verdict.Reason);
            Assert.Contains($"axis={verdict.Axis}", verdict.Reason);
        }
    }

    [Fact]
    public void Null_Stats_Throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => NarrativeQualityProbe.Analyze(null!, NarrativeQualityThresholds.Default));
    }

    [Fact]
    public void Null_Thresholds_Throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => NarrativeQualityProbe.Analyze(Healthy(), null!));
    }

    [Fact]
    public void Probe_Is_Deterministic_Across_Runs()
    {
        var a = NarrativeQualityProbe.Analyze(Healthy(), NarrativeQualityThresholds.Default);
        var b = NarrativeQualityProbe.Analyze(Healthy(), NarrativeQualityThresholds.Default);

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
    public void Threshold_Override_Per_Axis_Honoured()
    {
        var stats = new NarrativeFrameStats(0.4, 0.4, 0.4, 0.4);
        var loose = new NarrativeQualityThresholds(0.3, 0.3, 0.3, 0.3);
        var v = NarrativeQualityProbe.Analyze(stats, loose);

        Assert.All(v, x => Assert.Equal(SelfCertAxis.VerdictPass, x.Verdict));
    }
}
