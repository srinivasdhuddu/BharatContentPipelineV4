// Bharat Cinema OS · Tier 9.3 · ACPBR World Fog Directive lock gate.
// Env: RUN_TIER9_3_ACPBR_FOG_LOCK=1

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

namespace StackDiscipline.Tier93AcpbrFogLockGate;

public sealed class Tier93AcpbrFogLockGate
{
    private const string Ns = "cinema.acpbr.world.fog";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER9_3_ACPBR_FOG_LOCK") == "1";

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
            var p = AcpbrPhysicsBeyondRealismProjector.Project(c, i, D, E, N);
            cs.Add(c); ps.Add(p);
        }
        var v5 = MovieComposerV5.Compose(v4, v1, cs, ps, D, E, N);
        var regen = AcpbrRegenStrategyPlanner.Plan(v5, cs, ps, D, E, N);
        return AcpbrRenderInstructionTranslator.Translate(v5, ps, regen, D, E, N);
    }

    // ungated
    [Fact] public void Schema_Pinned()    => AcpbrWorldFogDirectivePacket.SchemaTag.Should().Be("cinema.acpbr.world.fog.v1");
    [Fact] public void Namespace_Pinned() => AcpbrWorldFogDirectiveComposer.Ns.Should().Be(Ns);
    [Fact] public void Reason_Format()    => AcpbrWorldFogDirectiveComposer.Reason("x").Should().Be(Ns + "/x");
    [Fact] public void ModeBuckets_Pinned()
    {
        AcpbrWorldFogDirectivePacket.ModeFor(0.0).Should().Be("off");
        AcpbrWorldFogDirectivePacket.ModeFor(0.0015).Should().Be("haze");
        AcpbrWorldFogDirectivePacket.ModeFor(0.005).Should().Be("soft");
        AcpbrWorldFogDirectivePacket.ModeFor(0.020).Should().Be("heavy");
    }
    [Fact] public void DensityRange_Pinned()
    {
        AcpbrWorldFogDirectivePacket.DensityMin.Should().Be(0.0);
        AcpbrWorldFogDirectivePacket.DensityMax.Should().Be(0.025);
    }

    // env-gated
    [Fact] public void Compose_Verify_RoundTrip()
    {
        if (!Active) return;
        var r = BuildRender("film-fog-rt");
        var p = AcpbrWorldFogDirectiveComposer.Compose(r, D, E, N);
        AcpbrWorldFogDirectiveComposer.Verify(p, E, N).Should().BeTrue();
        p.Directives.Should().HaveCount((int)r.BeatCount);
        p.SourceRenderPacketHashHex.Should().Be(r.PacketHashBlake2bHex);
    }

    [Fact] public void HighChaos_LowSanctity_ProducesHeavyOrSoftFog()
    {
        if (!Active) return;
        var storm = BuildRender("film-storm-fog",
            ensFor: i => MakeEns(i, 0.95, 0.05, 0.10, 0.05, 0.05, 0.95, 0.05, 0.70));
        var p = AcpbrWorldFogDirectiveComposer.Compose(storm, D, E, N);
        p.Directives.All(d => d.Density > 0.0).Should().BeTrue();
        p.Directives.Select(d => d.Mode).Distinct().Any(m => m == "soft" || m == "heavy").Should().BeTrue();
    }

    [Fact] public void HighSanctity_ProducesOffOrHazeFog()
    {
        if (!Active) return;
        var calm = BuildRender("film-calm-fog",
            ensFor: i => MakeEns(i, 0.05, 0.90, 0.05, 0.90, 0.95, 0.05, 0.30, 0.05));
        var p = AcpbrWorldFogDirectiveComposer.Compose(calm, D, E, N);
        p.Directives.All(d => d.Mode == "off" || d.Mode == "haze").Should().BeTrue();
    }

    [Fact] public void PositiveWarmth_PullsFogRedUp()
    {
        if (!Active) return;
        var warm = BuildRender("film-warmf",
            ensFor: i => MakeEns(i, 0.05, 0.90, 0.05, 0.90, 0.30, 0.05, 0.95, 0.05));
        var p = AcpbrWorldFogDirectiveComposer.Compose(warm, D, E, N);
        p.Directives[0].Red.Should().BeGreaterThan(p.Directives[0].Blue);
    }

    [Fact] public void NegativeWarmth_PullsFogBlueUp()
    {
        if (!Active) return;
        var cool = BuildRender("film-coolf",
            ensFor: i => MakeEns(i, 0.95, 0.05, 0.10, 0.05, 0.05, 0.95, 0.05, 0.70));
        var p = AcpbrWorldFogDirectiveComposer.Compose(cool, D, E, N);
        p.Directives[0].Blue.Should().BeGreaterThan(p.Directives[0].Red);
    }

    [Fact] public void Determinism_Replay()
    {
        if (!Active) return;
        var r = BuildRender("film-fog-det");
        var a = AcpbrWorldFogDirectiveComposer.Compose(r, D, E, N);
        var b = AcpbrWorldFogDirectiveComposer.Compose(r, D, E, N);
        b.PacketHashBlake2bHex.Should().Be(a.PacketHashBlake2bHex);
        b.SignatureHex.Should().Be(a.SignatureHex);
    }

    [Fact] public void Refuses_Null_Render()
    {
        if (!Active) return;
        Action act = () => AcpbrWorldFogDirectiveComposer.Compose(null!, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*render-null*");
    }

    [Fact] public void Refuses_Tampered_Render()
    {
        if (!Active) return;
        var r = BuildRender("film-fog-tr");
        var bad = r with { MovieId = r.MovieId + "-x" };
        Action act = () => AcpbrWorldFogDirectiveComposer.Compose(bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*render-unverified*");
    }

    [Fact] public void Verify_Rejects_OutOfRange_Density()
    {
        if (!Active) return;
        var r = BuildRender("film-fog-vrej");
        var p = AcpbrWorldFogDirectiveComposer.Compose(r, D, E, N);
        var d0 = p.Directives[0] with { Density = 0.5 };
        var bad = p with { Directives = p.Directives.Select((d, i) => i == 0 ? d0 : d).ToList() };
        AcpbrWorldFogDirectiveComposer.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Verify_Rejects_Mismatched_Mode()
    {
        if (!Active) return;
        var r = BuildRender("film-fog-vrej2");
        var p = AcpbrWorldFogDirectiveComposer.Compose(r, D, E, N);
        var d0 = p.Directives[0] with { Mode = "heavy" }; // density may not warrant heavy
        var modeMatch = AcpbrWorldFogDirectivePacket.ModeFor(p.Directives[0].Density) == "heavy";
        if (modeMatch)
        {
            // pick another beat
            for (int i = 0; i < p.Directives.Count; i++)
                if (AcpbrWorldFogDirectivePacket.ModeFor(p.Directives[i].Density) != "heavy")
                {
                    var di = p.Directives[i] with { Mode = "heavy" };
                    var b2 = p with { Directives = p.Directives.Select((d, k) => k == i ? di : d).ToList() };
                    AcpbrWorldFogDirectiveComposer.Verify(b2, E, N).Should().BeFalse();
                    return;
                }
        }
        var bad = p with { Directives = p.Directives.Select((d, i) => i == 0 ? d0 : d).ToList() };
        AcpbrWorldFogDirectiveComposer.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Extremes_Verify()
    {
        if (!Active) return;
        var hi = BuildRender("film-fog-hi", ensFor: i => MakeEns(i, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0));
        var lo = BuildRender("film-fog-lo", ensFor: i => MakeEns(i, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0));
        AcpbrWorldFogDirectiveComposer.Verify(AcpbrWorldFogDirectiveComposer.Compose(hi, D, E, N), E, N).Should().BeTrue();
        AcpbrWorldFogDirectiveComposer.Verify(AcpbrWorldFogDirectiveComposer.Compose(lo, D, E, N), E, N).Should().BeTrue();
    }
}
