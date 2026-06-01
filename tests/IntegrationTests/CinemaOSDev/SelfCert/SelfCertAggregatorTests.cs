// Bharat Cinema OS · Stage-1 Development · E0.5.S5 tests — Aggregator + Gate.

using System;
using System.Collections.Immutable;
using SharedLibrary.Intelligence.Lab.SelfCert;

namespace IntegrationTests.CinemaOSDev.SelfCert;

[Trait("Phase", "Dev-S5")]
public sealed class SelfCertAggregatorTests
{
    private static SelfCertVerdict Pass(string axis)
        => new(axis, 0.9, 0.5, SelfCertAxis.VerdictPass,
               $"cinema.dev.selfcert.fixture|axis={axis}|score=0.9");

    private static SelfCertVerdict Fail(string axis)
        => new(axis, 0.1, 0.5, SelfCertAxis.VerdictFail,
               $"cinema.dev.selfcert.fixture|axis={axis}|score=0.1");

    private static SelfCertVerdict Frozen(string axis)
        => new(axis, double.NaN, 0.5, SelfCertAxis.VerdictFrozen,
               $"cinema.dev.selfcert.fixture|axis={axis}|frozen");

    private static SelfCertVerdict Skipped(string axis)
        => new(axis, double.NaN, 0.0, SelfCertAxis.VerdictSkipped,
               $"cinema.dev.selfcert.fixture|axis={axis}|skipped");

    private static ImmutableArray<SelfCertVerdict> AllPass()
        => ImmutableArray.CreateRange(new[]
        {
            Pass(SelfCertAxis.VideoMotionEnergy),
            Pass(SelfCertAxis.VideoFrozenFrame),
            Skipped(SelfCertAxis.VideoScenePacing),
            Pass(SelfCertAxis.VideoExposure),
            Skipped(SelfCertAxis.VideoFacePresence),
            Pass(SelfCertAxis.AudioLufs),
            Pass(SelfCertAxis.AudioTruePeak),
            Pass(SelfCertAxis.AudioSilenceRatio),
            Skipped(SelfCertAxis.AudioVoiceVsMusic),
            Pass(SelfCertAxis.NarrativeHook),
            Pass(SelfCertAxis.NarrativeKeptPromise),
            Pass(SelfCertAxis.NarrativeBeatOnMusic),
            Pass(SelfCertAxis.NarrativeReflective),
        });

    private static SelfCertAggregateInputs Inputs(
        bool privacyFrozen = false,
        int regenAttempts = 0,
        int maxRegenAttempts = 2)
        => new(
            Seed: "seed-1",
            ModelVersionWeightsHash: "weights-A",
            PrivacyFrozen: privacyFrozen,
            RegenAttempts: regenAttempts,
            MaxRegenAttempts: maxRegenAttempts,
            RegenEligibleAxes: SelfCertAggregator.DefaultRegenEligibleAxes);

    [Fact]
    public void AllPass_Produces_AggregatePass()
    {
        var r = SelfCertAggregator.Aggregate(AllPass(), Inputs());

        Assert.Equal(SelfCertAxis.AggregatePass, r.FinalVerdict);
        Assert.Null(r.RegenAxis);
        Assert.Equal(64, r.CacheKeyHex.Length);
        Assert.Contains(SelfCertAggregator.Ns, r.Reason);
    }

    [Fact]
    public void PrivacyFrozen_Forces_AggregateFrozen()
    {
        var r = SelfCertAggregator.Aggregate(AllPass(), Inputs(privacyFrozen: true));

        Assert.Equal(SelfCertAxis.AggregateFrozen, r.FinalVerdict);
        Assert.Null(r.RegenAxis);
        Assert.Contains("privacy-budget-frozen", r.Reason);
    }

    [Fact]
    public void Axis_Frozen_Forces_AggregateFrozen()
    {
        var perAxis = AllPass().SetItem(0, Frozen(SelfCertAxis.VideoMotionEnergy));
        var r = SelfCertAggregator.Aggregate(perAxis, Inputs());

        Assert.Equal(SelfCertAxis.AggregateFrozen, r.FinalVerdict);
        Assert.Contains("axis-frozen", r.Reason);
    }

    [Fact]
    public void Single_Eligible_Fail_With_Attempts_Yields_RegenAxis()
    {
        var perAxis = AllPass().SetItem(0, Fail(SelfCertAxis.VideoMotionEnergy));
        var r = SelfCertAggregator.Aggregate(perAxis, Inputs(regenAttempts: 0));

        Assert.Equal(SelfCertAxis.AggregateRegenAxis, r.FinalVerdict);
        Assert.Equal(SelfCertAxis.VideoMotionEnergy, r.RegenAxis);
        Assert.Contains("axis=video.motionEnergy", r.Reason);
        Assert.Contains("attempt=1/2", r.Reason);
    }

    [Fact]
    public void Single_Eligible_Fail_With_Exhausted_Attempts_Yields_AggregateFail()
    {
        var perAxis = AllPass().SetItem(0, Fail(SelfCertAxis.VideoMotionEnergy));
        var r = SelfCertAggregator.Aggregate(perAxis, Inputs(regenAttempts: 2, maxRegenAttempts: 2));

        Assert.Equal(SelfCertAxis.AggregateFail, r.FinalVerdict);
        Assert.Null(r.RegenAxis);
        Assert.Contains("regen-attempts-exhausted", r.Reason);
    }

    [Fact]
    public void Single_Ineligible_Fail_Yields_AggregateFail()
    {
        // narrative.hook is NOT in the default regen-eligible set.
        var perAxis = AllPass().SetItem(9, Fail(SelfCertAxis.NarrativeHook));
        var r = SelfCertAggregator.Aggregate(perAxis, Inputs());

        Assert.Equal(SelfCertAxis.AggregateFail, r.FinalVerdict);
        Assert.Contains("ineligible-axis-fail", r.Reason);
        Assert.Contains("narrative.hook", r.Reason);
    }

    [Fact]
    public void Multi_Axis_Fail_Yields_AggregateFail()
    {
        var perAxis = AllPass()
            .SetItem(0, Fail(SelfCertAxis.VideoMotionEnergy))
            .SetItem(5, Fail(SelfCertAxis.AudioLufs));
        var r = SelfCertAggregator.Aggregate(perAxis, Inputs());

        Assert.Equal(SelfCertAxis.AggregateFail, r.FinalVerdict);
        Assert.Contains("multi-axis-fail", r.Reason);
        Assert.Contains("video.motionEnergy", r.Reason);
        Assert.Contains("audio.lufs", r.Reason);
    }

    [Fact]
    public void Privacy_Beats_Fail()
    {
        // Even with a fail, privacy-frozen scope returns Frozen.
        var perAxis = AllPass().SetItem(0, Fail(SelfCertAxis.VideoMotionEnergy));
        var r = SelfCertAggregator.Aggregate(perAxis, Inputs(privacyFrozen: true));

        Assert.Equal(SelfCertAxis.AggregateFrozen, r.FinalVerdict);
    }

    [Fact]
    public void Aggregate_Includes_CacheKey()
    {
        var r = SelfCertAggregator.Aggregate(AllPass(), Inputs());
        Assert.False(string.IsNullOrEmpty(r.CacheKeyHex));
        Assert.Equal(64, r.CacheKeyHex.Length);
    }

    [Fact]
    public void Aggregate_Is_Deterministic()
    {
        var a = SelfCertAggregator.Aggregate(AllPass(), Inputs());
        var b = SelfCertAggregator.Aggregate(AllPass(), Inputs());

        Assert.Equal(a.FinalVerdict, b.FinalVerdict);
        Assert.Equal(a.RegenAxis,    b.RegenAxis);
        Assert.Equal(a.CacheKeyHex,  b.CacheKeyHex);
        Assert.Equal(a.Reason,       b.Reason);
    }

    [Fact]
    public void Default_PerAxis_Throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => SelfCertAggregator.Aggregate(default, Inputs()));
    }

    [Fact]
    public void Null_Inputs_Throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => SelfCertAggregator.Aggregate(AllPass(), null!));
    }
}
