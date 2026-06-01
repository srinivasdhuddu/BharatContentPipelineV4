// Bharat Cinema OS · Tier 10.5 · Continuity Auditor lock gate.
// Env: RUN_TIER10_5_CONTINUITY_LOCK=1

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Acpbr.V1;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ens.V1;
using Xunit;

namespace StackDiscipline.Tier105ContinuityLockGate;

public sealed class Tier105ContinuityLockGate
{
    private const string Ns = "cinema.acpbr.continuity";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER10_5_CONTINUITY_LOCK") == "1";

    private static CinemaOsRequest MakeRequest() =>
        CinemaOsRequestSigner.Sign(CinemaOsRequestSigner.Assemble(
            "job-1", StoryCategory.T7KrishnaArjunaMythology, NativityLane.N01Telugu,
            OutputFormat.F6MythologicalRuntime, DimensionalStyle.Dim3DFull, 42, "2026-05-04T12:00:00Z"), D, E, N);

    private static EnsEmotionalTensor MakeEns(long beat,
        double tension = 0.5, double divinity = 0.5, double grief = 0.2, double intimacy = 0.4,
        double awe = 0.3, double fear = 0.2, double hope = 0.6, double warPressure = 0.3) =>
        EnsEmotionalTensorSigner.Sign(EnsEmotionalTensorSigner.Assemble(
            beat.ToString(System.Globalization.CultureInfo.InvariantCulture),
            tension, divinity, grief, intimacy, awe, fear, hope, warPressure), D, E, N);

    private static CinemaMoviePipelineResult Pipeline(string movieId, Func<long, EnsEmotionalTensor>? ensFor = null)
    {
        var req = MakeRequest();
        var v1  = MovieFixtureHelper.BuildV1(movieId, D, E, N);
        var v2  = MovieFixtureHelper.BuildV2(movieId, D, E, N);
        ensFor ??= b => MakeEns(b);
        var ens = new List<EnsEmotionalTensor>((int)v1.BeatCount);
        for (int i = 0; i < v1.BeatCount; i++) ens.Add(ensFor(i));
        return CinemaMoviePipelineOrchestrator.ComposeFromV2(movieId, v1, v2, req, ens, D, E, N);
    }

    // ungated
    [Fact] public void Schema_Pinned()    => AcpbrContinuityReport.SchemaTag.Should().Be("cinema.acpbr.continuity.v1");
    [Fact] public void Namespace_Pinned() => AcpbrContinuityAuditor.Ns.Should().Be(Ns);
    [Fact] public void Reason_Format()    => AcpbrContinuityAuditor.Reason("x").Should().Be(Ns + "/x");
    [Fact] public void Threshold_Pins()
    {
        AcpbrContinuityReport.TempoWarnDelta.Should().Be(0.40);
        AcpbrContinuityReport.TempoHardDelta.Should().Be(1.00);
        AcpbrContinuityReport.AudioKeyWarnDelta.Should().Be(3.0);
        AcpbrContinuityReport.AudioKeyHardDelta.Should().Be(5.0);
    }

    // env-gated
    [Fact] public void Audit_Verify_RoundTrip()
    {
        if (!Active) return;
        var p = Pipeline("film-cty-rt");
        var r = AcpbrContinuityAuditor.Audit(p.Manifest, p.Render, p.Fog, p.Audio, D, E, N);
        AcpbrContinuityAuditor.Verify(r, E, N).Should().BeTrue();
        r.SourceDeliveryManifestHashHex.Should().Be(p.Manifest.ManifestHashBlake2bHex);
        r.TransitionCount.Should().Be(p.Manifest.BeatCount - 1);
    }

    [Fact] public void SteadyState_NoHardFlags()
    {
        if (!Active) return;
        // all beats identical ENS → no transitions cross thresholds
        var p = Pipeline("film-cty-steady", ensFor: i => MakeEns(i));
        var r = AcpbrContinuityAuditor.Audit(p.Manifest, p.Render, p.Fog, p.Audio, D, E, N);
        r.HardFlagCount.Should().Be(0);
    }

    [Fact] public void Whiplash_ProducesHardFlags()
    {
        if (!Active) return;
        // alternate divine vs terror beats → audio key swings, warmth swings
        var p = Pipeline("film-cty-whip", ensFor: i => (i % 2 == 0)
            ? MakeEns(i, 0.05, 0.95, 0.05, 0.95, 0.95, 0.05, 0.95, 0.05)
            : MakeEns(i, 0.95, 0.05, 0.10, 0.05, 0.05, 0.95, 0.05, 0.70));
        var r = AcpbrContinuityAuditor.Audit(p.Manifest, p.Render, p.Fog, p.Audio, D, E, N);
        (r.HardFlagCount + r.WarnFlagCount).Should().BeGreaterThan(0);
        r.Flags.Any(f => f.Axis == "audio-key" || f.Axis == "warmth" || f.Axis == "bloom").Should().BeTrue();
    }

    [Fact] public void CountInvariant_SumsMatchFlagsCount()
    {
        if (!Active) return;
        var p = Pipeline("film-cty-counts", ensFor: i => (i % 2 == 0)
            ? MakeEns(i, 0.05, 0.95, 0.05, 0.95, 0.95, 0.05, 0.95, 0.05)
            : MakeEns(i, 0.95, 0.05, 0.10, 0.05, 0.05, 0.95, 0.05, 0.70));
        var r = AcpbrContinuityAuditor.Audit(p.Manifest, p.Render, p.Fog, p.Audio, D, E, N);
        (r.InfoFlagCount + r.WarnFlagCount + r.HardFlagCount).Should().Be(r.Flags.Count);
        r.Flags.All(f => f.ToBeat == f.FromBeat + 1).Should().BeTrue();
    }

    [Fact] public void Determinism_Replay()
    {
        if (!Active) return;
        var p = Pipeline("film-cty-det");
        var a = AcpbrContinuityAuditor.Audit(p.Manifest, p.Render, p.Fog, p.Audio, D, E, N);
        var b = AcpbrContinuityAuditor.Audit(p.Manifest, p.Render, p.Fog, p.Audio, D, E, N);
        b.ReportHashBlake2bHex.Should().Be(a.ReportHashBlake2bHex);
        b.SignatureHex.Should().Be(a.SignatureHex);
    }

    [Fact] public void Refuses_Null_Inputs()
    {
        if (!Active) return;
        var p = Pipeline("film-cty-null");
        ((Action)(() => AcpbrContinuityAuditor.Audit(null!, p.Render, p.Fog, p.Audio, D, E, N)))
            .Should().Throw<InvalidOperationException>().WithMessage("*manifest-null*");
        ((Action)(() => AcpbrContinuityAuditor.Audit(p.Manifest, null!, p.Fog, p.Audio, D, E, N)))
            .Should().Throw<InvalidOperationException>().WithMessage("*render-null*");
    }

    [Fact] public void Refuses_CrossMovie_RenderSubstitution()
    {
        if (!Active) return;
        var a = Pipeline("film-cty-A");
        var b = Pipeline("film-cty-B");
        Action act = () => AcpbrContinuityAuditor.Audit(a.Manifest, b.Render, a.Fog, a.Audio, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*link|render*");
    }

    [Fact] public void Verify_Rejects_Tampered_Severity()
    {
        if (!Active) return;
        var p = Pipeline("film-cty-vrej", ensFor: i => (i % 2 == 0)
            ? MakeEns(i, 0.05, 0.95, 0.05, 0.95, 0.95, 0.05, 0.95, 0.05)
            : MakeEns(i, 0.95, 0.05, 0.10, 0.05, 0.05, 0.95, 0.05, 0.70));
        var r = AcpbrContinuityAuditor.Audit(p.Manifest, p.Render, p.Fog, p.Audio, D, E, N);
        if (r.Flags.Count == 0) return; // nothing to tamper with
        var f0 = r.Flags[0] with { Severity = "bogus" };
        var bad = r with { Flags = r.Flags.Select((f, i) => i == 0 ? f0 : f).ToList() };
        AcpbrContinuityAuditor.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Verify_Rejects_TransitionCount_Tamper()
    {
        if (!Active) return;
        var p = Pipeline("film-cty-vrej2");
        var r = AcpbrContinuityAuditor.Audit(p.Manifest, p.Render, p.Fog, p.Audio, D, E, N);
        var bad = r with { TransitionCount = r.TransitionCount + 5 };
        AcpbrContinuityAuditor.Verify(bad, E, N).Should().BeFalse();
    }
}
