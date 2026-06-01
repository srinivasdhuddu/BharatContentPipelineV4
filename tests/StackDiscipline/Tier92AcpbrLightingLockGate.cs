// Bharat Cinema OS · Tier 9.2 · ACPBR Lighting Directive lock gate.
// Env: RUN_TIER9_2_ACPBR_LIGHTING_LOCK=1
// Proves the 3-point lighting pattern responds to physics warmth + bloom + chaos
// as the locked closed-form combinators dictate.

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

namespace StackDiscipline.Tier92AcpbrLightingLockGate;

public sealed class Tier92AcpbrLightingLockGate
{
    private const string Ns = "cinema.acpbr.lighting.directive";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER9_2_ACPBR_LIGHTING_LOCK") == "1";

    private static CinemaOsRequest MakeRequest() =>
        CinemaOsRequestSigner.Sign(
            CinemaOsRequestSigner.Assemble(
                jobId:  "job-1",
                story:  StoryCategory.T7KrishnaArjunaMythology,
                lane:   NativityLane.N01Telugu,
                format: OutputFormat.F6MythologicalRuntime,
                dim:    DimensionalStyle.Dim3DFull,
                seed:   42,
                utcIso: "2026-05-04T12:00:00Z"),
            D, E, N);

    private static EnsEmotionalTensor MakeEns(long beat,
        double tension = 0.5, double divinity = 0.5, double grief = 0.2, double intimacy = 0.4,
        double awe = 0.3, double fear = 0.2, double hope = 0.6, double warPressure = 0.3) =>
        EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble(beat.ToString(System.Globalization.CultureInfo.InvariantCulture),
                tension, divinity, grief, intimacy, awe, fear, hope, warPressure),
            D, E, N);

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

    // ---------- ungated pins ----------
    [Fact] public void Schema_Pinned() => AcpbrLightingDirectivePacket.SchemaTag.Should().Be("cinema.acpbr.lighting.directive.v1");
    [Fact] public void Namespace_Pinned() => AcpbrLightingDirectiveComposer.Ns.Should().Be(Ns);
    [Fact] public void Reason_Format_Pinned() => AcpbrLightingDirectiveComposer.Reason("x").Should().Be(Ns + "/x");
    [Fact] public void CanonicalRoles_Pinned()
    {
        AcpbrLightingDirectivePacket.CanonicalRoles.Should().Equal("key", "fill", "rim");
        AcpbrLightingDirectivePacket.ChannelCount.Should().Be(3);
    }

    // ---------- env-gated facts ----------
    [Fact] public void Compose_Verify_RoundTrip()
    {
        if (!Active) return;
        var r = BuildRender("film-rt");
        var p = AcpbrLightingDirectiveComposer.Compose(r, D, E, N);
        AcpbrLightingDirectiveComposer.Verify(p, E, N).Should().BeTrue();
        p.Directives.Should().HaveCount((int)r.BeatCount);
        p.SourceRenderPacketHashHex.Should().Be(r.PacketHashBlake2bHex);
    }

    [Fact] public void EveryBeat_HasThreeRoles_InCanonicalOrder()
    {
        if (!Active) return;
        var r = BuildRender("film-roles");
        var p = AcpbrLightingDirectiveComposer.Compose(r, D, E, N);
        foreach (var dr in p.Directives)
        {
            dr.Channels.Select(c => c.Role).Should().Equal("key", "fill", "rim");
            dr.Channels[2].SizeScale.Should().BeGreaterThan(0.0); // RIM only
        }
    }

    [Fact] public void HighSanctity_LiftsKeyAndRimStrength()
    {
        if (!Active) return;
        var sanct = BuildRender("film-sanct", ensFor: i => MakeEns(i, 0.05, 0.90, 0.05, 0.90, 0.95, 0.05, 0.30, 0.05));
        var dim   = BuildRender("film-dim",   ensFor: i => MakeEns(i, 0.30, 0.30, 0.20, 0.30, 0.10, 0.20, 0.30, 0.20));
        var ps    = AcpbrLightingDirectiveComposer.Compose(sanct, D, E, N);
        var pd    = AcpbrLightingDirectiveComposer.Compose(dim,   D, E, N);
        ps.Directives[0].Channels[0].Strength.Should().BeGreaterThan(pd.Directives[0].Channels[0].Strength);
        ps.Directives[0].Channels[2].Strength.Should().BeGreaterThan(pd.Directives[0].Channels[2].Strength);
    }

    [Fact] public void PositiveWarmth_PullsKeyRed_Up()
    {
        if (!Active) return;
        // high joy+empathy → positive curvature → warm.
        var warm = BuildRender("film-warm", ensFor: i => MakeEns(i, 0.05, 0.60, 0.05, 0.80, 0.20, 0.05, 0.90, 0.05));
        var p = AcpbrLightingDirectiveComposer.Compose(warm, D, E, N);
        foreach (var dr in p.Directives)
        {
            dr.ColorTempBias.Should().BeGreaterThan(0.0);
            dr.Channels[0].Red.Should().BeGreaterThan(0.99); // base 1.0 + warm bump, clamped
        }
    }

    [Fact] public void NegativeWarmth_PullsFillBlue_Up()
    {
        if (!Active) return;
        var cool = BuildRender("film-cool", ensFor: i => MakeEns(i, 0.95, 0.05, 0.10, 0.05, 0.05, 0.95, 0.05, 0.60));
        var p = AcpbrLightingDirectiveComposer.Compose(cool, D, E, N);
        foreach (var dr in p.Directives)
        {
            dr.ColorTempBias.Should().BeLessThan(0.0);
            dr.Channels[1].Blue.Should().BeGreaterThan(0.99); // base 1.0 + cool bump, clamped
        }
    }

    [Fact] public void HighChaos_JittersRimSize()
    {
        if (!Active) return;
        var calm  = BuildRender("film-calm-r", ensFor: i => MakeEns(i, 0.30, 0.30, 0.20, 0.30, 0.30, 0.20, 0.50, 0.20));
        var storm = BuildRender("film-storm",  ensFor: i => MakeEns(i, 0.95, 0.05, 0.10, 0.05, 0.05, 0.95, 0.05, 0.70));
        var pc = AcpbrLightingDirectiveComposer.Compose(calm,  D, E, N);
        var ps = AcpbrLightingDirectiveComposer.Compose(storm, D, E, N);
        pc.Directives[0].Channels[2].SizeScale.Should().BeLessThan(ps.Directives[0].Channels[2].SizeScale);
    }

    [Fact] public void Determinism_Replay()
    {
        if (!Active) return;
        var r = BuildRender("film-det");
        var a = AcpbrLightingDirectiveComposer.Compose(r, D, E, N);
        var b = AcpbrLightingDirectiveComposer.Compose(r, D, E, N);
        b.PacketHashBlake2bHex.Should().Be(a.PacketHashBlake2bHex);
        b.SignatureHex.Should().Be(a.SignatureHex);
    }

    [Fact] public void Refuses_Null_Render()
    {
        if (!Active) return;
        Action act = () => AcpbrLightingDirectiveComposer.Compose(null!, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*render-null*");
    }

    [Fact] public void Refuses_Tampered_Render()
    {
        if (!Active) return;
        var r = BuildRender("film-tr");
        var bad = r with { MovieId = r.MovieId + "-x" };
        Action act = () => AcpbrLightingDirectiveComposer.Compose(bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*render-unverified*");
    }

    [Fact] public void Verify_Rejects_OutOfRange_Color()
    {
        if (!Active) return;
        var r = BuildRender("film-vrej");
        var p = AcpbrLightingDirectiveComposer.Compose(r, D, E, N);
        var dr  = p.Directives[0];
        var ch0 = dr.Channels[0] with { Red = 2.0 };
        var bad = p with { Directives = p.Directives.Select((d, i) => i == 0
            ? d with { Channels = new[] { ch0, d.Channels[1], d.Channels[2] } }
            : d).ToList() };
        AcpbrLightingDirectiveComposer.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Verify_Rejects_WrongRoleOrder()
    {
        if (!Active) return;
        var r = BuildRender("film-vrej2");
        var p = AcpbrLightingDirectiveComposer.Compose(r, D, E, N);
        var d0 = p.Directives[0];
        var swapped = new[] { d0.Channels[1], d0.Channels[0], d0.Channels[2] }; // fill before key
        var bad = p with { Directives = p.Directives.Select((d, i) => i == 0
            ? d with { Channels = swapped }
            : d).ToList() };
        AcpbrLightingDirectiveComposer.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void AllExtremes_Verify_Successfully()
    {
        if (!Active) return;
        var hi = BuildRender("film-hi", ensFor: i => MakeEns(i, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0, 1.0));
        var lo = BuildRender("film-lo", ensFor: i => MakeEns(i, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0));
        AcpbrLightingDirectiveComposer.Verify(AcpbrLightingDirectiveComposer.Compose(hi, D, E, N), E, N).Should().BeTrue();
        AcpbrLightingDirectiveComposer.Verify(AcpbrLightingDirectiveComposer.Compose(lo, D, E, N), E, N).Should().BeTrue();
    }
}
