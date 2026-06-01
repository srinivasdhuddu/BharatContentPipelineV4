// Bharat Cinema OS · Tier 10.2 · ACPBR Audio Score Directive lock gate.
// Env: RUN_TIER10_2_ACPBR_AUDIO_LOCK=1

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Acpbr.V1;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Movie.V1;
using SharedLibrary.Intelligence.Movie.V2;
using SharedLibrary.Intelligence.Movie.V3;
using SharedLibrary.Intelligence.Movie.V4;
using SharedLibrary.Intelligence.Movie.V5;
using SharedLibrary.Intelligence.Ple.V1;
using SharedLibrary.Intelligence.Upc.V1.Compile;
using Xunit;

namespace StackDiscipline.Tier102AcpbrAudioLockGate;

public sealed class Tier102AcpbrAudioLockGate
{
    private const string Ns = "cinema.acpbr.audio.score";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER10_2_ACPBR_AUDIO_LOCK") == "1";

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

    private static AcpbrRenderInstructionPacket BuildRender(string movieId, Func<long, EnsEmotionalTensor>? ensFor = null)
    {
        var req  = MakeRequest();
        var plan = UpcPerformancePlanCompiler.Compile(req, D, E, N);
        var v1   = MovieFixtureHelper.BuildV1(movieId, D, E, N);
        var v2   = MovieFixtureHelper.BuildV2(movieId, D, E, N);
        var v3   = MovieComposerV3.Compose(movieId, v2, req, plan, D, E, N);
        var pkt  = PleGrammarAuditor.Audit(req.NativityLane, D, E, N);
        var v4   = MovieComposerV4.Compose(v3, req, pkt, D, E, N);
        ensFor ??= b => MakeEns(b);
        var cs = new List<AcpbrAudienceConsciousnessTensor>((int)v1.BeatCount);
        var ps = new List<AcpbrPhysicsBeyondRealismField>((int)v1.BeatCount);
        for (int i = 0; i < v1.BeatCount; i++)
        {
            var c = AcpbrConsciousnessProjector.ProjectFromEns(v1, i, ensFor(i), D, E, N);
            cs.Add(c); ps.Add(AcpbrPhysicsBeyondRealismProjector.Project(c, i, D, E, N));
        }
        var v5    = MovieComposerV5.Compose(v4, v1, cs, ps, D, E, N);
        var regen = AcpbrRegenStrategyPlanner.Plan(v5, cs, ps, D, E, N);
        return AcpbrRenderInstructionTranslator.Translate(v5, ps, regen, D, E, N);
    }

    // ungated
    [Fact] public void Schema_Pinned()    => AcpbrAudioScoreDirectivePacket.SchemaTag.Should().Be("cinema.acpbr.audio.score.v1");
    [Fact] public void Namespace_Pinned() => AcpbrAudioScoreDirectiveComposer.Ns.Should().Be(Ns);
    [Fact] public void Reason_Format()    => AcpbrAudioScoreDirectiveComposer.Reason("x").Should().Be(Ns + "/x");
    [Fact] public void ModeBuckets_Pinned()
    {
        AcpbrAudioScoreDirectivePacket.ModeFor(0.10, 0.0).Should().Be("silence");
        AcpbrAudioScoreDirectivePacket.ModeFor(0.30, 0.0).Should().Be("ambient");
        AcpbrAudioScoreDirectivePacket.ModeFor(0.80, 0.30).Should().Be("thematic");
        AcpbrAudioScoreDirectivePacket.ModeFor(0.80, 0.70).Should().Be("climactic");
    }

    // env-gated
    [Fact] public void Compose_Verify_RoundTrip()
    {
        if (!Active) return;
        var r = BuildRender("film-audio-rt");
        var p = AcpbrAudioScoreDirectiveComposer.Compose(r, D, E, N);
        AcpbrAudioScoreDirectiveComposer.Verify(p, E, N).Should().BeTrue();
        p.Directives.Should().HaveCount((int)r.BeatCount);
        p.SourceRenderPacketHashHex.Should().Be(r.PacketHashBlake2bHex);
    }

    [Fact] public void HighSanctity_LiftsKey_ExtendsReverb()
    {
        if (!Active) return;
        var sanct = BuildRender("film-audio-sanct",
            ensFor: i => MakeEns(i, 0.05, 0.90, 0.05, 0.90, 0.95, 0.05, 0.30, 0.05));
        var p = AcpbrAudioScoreDirectiveComposer.Compose(sanct, D, E, N);
        p.Directives[0].KeyShiftSemitones.Should().BeGreaterThan(0.0);
        p.Directives[0].ReverbTailSeconds.Should().BeGreaterThan(2.0);
    }

    [Fact] public void HighChaos_LowSanctity_DropsKey_LiftsPercussion()
    {
        if (!Active) return;
        var storm = BuildRender("film-audio-storm",
            ensFor: i => MakeEns(i, 0.95, 0.05, 0.10, 0.05, 0.05, 0.95, 0.05, 0.70));
        var p = AcpbrAudioScoreDirectiveComposer.Compose(storm, D, E, N);
        p.Directives[0].KeyShiftSemitones.Should().BeLessThan(0.0);
        p.Directives[0].PercussionEnergy.Should().BeGreaterThan(0.3);
        p.Directives.Any(d => d.Mode == "climactic" || d.Mode == "thematic").Should().BeTrue();
    }

    [Fact] public void NegativeWarmth_LiftsDrone()
    {
        if (!Active) return;
        var cool = BuildRender("film-audio-cool",
            ensFor: i => MakeEns(i, 0.95, 0.05, 0.10, 0.05, 0.05, 0.95, 0.05, 0.70));
        var warm = BuildRender("film-audio-warm",
            ensFor: i => MakeEns(i, 0.05, 0.90, 0.05, 0.90, 0.30, 0.05, 0.95, 0.05));
        var pc = AcpbrAudioScoreDirectiveComposer.Compose(cool, D, E, N);
        var pw = AcpbrAudioScoreDirectiveComposer.Compose(warm, D, E, N);
        pc.Directives[0].DroneDensity.Should().BeGreaterThan(pw.Directives[0].DroneDensity);
    }

    [Fact] public void TempoIs_Inverse_Of_FrameDuration()
    {
        if (!Active) return;
        var r = BuildRender("film-audio-tempo");
        var p = AcpbrAudioScoreDirectiveComposer.Compose(r, D, E, N);
        for (int i = 0; i < p.Directives.Count; i++)
        {
            double frame = r.Instructions[i].FrameDurationMultiplier;
            double tempo = p.Directives[i].TempoMultiplier;
            // tempo ≈ 1/frame, both within range, monotonic-inverse check
            (tempo * Math.Max(0.25, frame)).Should().BeApproximately(1.0, 0.001);
        }
    }

    [Fact] public void Determinism_Replay()
    {
        if (!Active) return;
        var r = BuildRender("film-audio-det");
        var a = AcpbrAudioScoreDirectiveComposer.Compose(r, D, E, N);
        var b = AcpbrAudioScoreDirectiveComposer.Compose(r, D, E, N);
        b.PacketHashBlake2bHex.Should().Be(a.PacketHashBlake2bHex);
        b.SignatureHex.Should().Be(a.SignatureHex);
    }

    [Fact] public void Refuses_Null_Render()
    {
        if (!Active) return;
        Action act = () => AcpbrAudioScoreDirectiveComposer.Compose(null!, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*render-null*");
    }

    [Fact] public void Refuses_Tampered_Render()
    {
        if (!Active) return;
        var r = BuildRender("film-audio-tr");
        var bad = r with { MovieId = r.MovieId + "-x" };
        Action act = () => AcpbrAudioScoreDirectiveComposer.Compose(bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*render-unverified*");
    }

    [Fact] public void Verify_Rejects_OutOfRange_Tempo()
    {
        if (!Active) return;
        var r = BuildRender("film-audio-vrej");
        var p = AcpbrAudioScoreDirectiveComposer.Compose(r, D, E, N);
        var d0 = p.Directives[0] with { TempoMultiplier = 99.0 };
        var bad = p with { Directives = p.Directives.Select((d, i) => i == 0 ? d0 : d).ToList() };
        AcpbrAudioScoreDirectiveComposer.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Verify_Rejects_Mismatched_Mode()
    {
        if (!Active) return;
        var r = BuildRender("film-audio-vrej2");
        var p = AcpbrAudioScoreDirectiveComposer.Compose(r, D, E, N);
        for (int i = 0; i < p.Directives.Count; i++)
        {
            var di = p.Directives[i];
            var expected = AcpbrAudioScoreDirectivePacket.ModeFor(di.DynamicLevel, di.PercussionEnergy);
            string wrong = expected == "climactic" ? "silence" : "climactic";
            var di2 = di with { Mode = wrong };
            var bad = p with { Directives = p.Directives.Select((d, k) => k == i ? di2 : d).ToList() };
            AcpbrAudioScoreDirectiveComposer.Verify(bad, E, N).Should().BeFalse();
            return;
        }
    }

    [Fact] public void Extremes_Verify()
    {
        if (!Active) return;
        var hi = BuildRender("film-audio-hi", ensFor: i => MakeEns(i, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0));
        var lo = BuildRender("film-audio-lo", ensFor: i => MakeEns(i, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0));
        AcpbrAudioScoreDirectiveComposer.Verify(AcpbrAudioScoreDirectiveComposer.Compose(hi, D, E, N), E, N).Should().BeTrue();
        AcpbrAudioScoreDirectiveComposer.Verify(AcpbrAudioScoreDirectiveComposer.Compose(lo, D, E, N), E, N).Should().BeTrue();
    }
}
