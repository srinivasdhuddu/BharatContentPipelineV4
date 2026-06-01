// Bharat Cinema OS · Tier 9.4 · BeatSceneAssemblyPacket lock gate.
// Env: RUN_TIER9_4_ACPBR_SCENE_LOCK=1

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

namespace StackDiscipline.Tier94AcpbrSceneLockGate;

public sealed class Tier94AcpbrSceneLockGate
{
    private const string Ns = "cinema.acpbr.beat.scene";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER9_4_ACPBR_SCENE_LOCK") == "1";

    private static CinemaOsRequest MakeRequest() =>
        CinemaOsRequestSigner.Sign(CinemaOsRequestSigner.Assemble(
            "job-1", StoryCategory.T7KrishnaArjunaMythology, NativityLane.N01Telugu,
            OutputFormat.F6MythologicalRuntime, DimensionalStyle.Dim3DFull, 42, "2026-05-04T12:00:00Z"), D, E, N);

    private static EnsEmotionalTensor MakeEns(long beat) =>
        EnsEmotionalTensorSigner.Sign(EnsEmotionalTensorSigner.Assemble(
            beat.ToString(System.Globalization.CultureInfo.InvariantCulture),
            0.5, 0.5, 0.2, 0.4, 0.3, 0.2, 0.6, 0.3), D, E, N);

    private static (AcpbrRenderInstructionPacket render,
                    AcpbrLightingDirectivePacket lighting,
                    AcpbrWorldFogDirectivePacket fog) BuildAll(string movieId)
    {
        var req  = MakeRequest();
        var plan = UpcPerformancePlanCompiler.Compile(req, D, E, N);
        var v1   = MovieFixtureHelper.BuildV1(movieId, D, E, N);
        var v2   = MovieFixtureHelper.BuildV2(movieId, D, E, N);
        var v3   = MovieComposerV3.Compose(movieId, v2, req, plan, D, E, N);
        var pkt  = PleGrammarAuditor.Audit(req.NativityLane, D, E, N);
        var v4   = MovieComposerV4.Compose(v3, req, pkt, D, E, N);
        var cs = new List<AcpbrAudienceConsciousnessTensor>((int)v1.BeatCount);
        var ps = new List<AcpbrPhysicsBeyondRealismField>((int)v1.BeatCount);
        for (int i = 0; i < v1.BeatCount; i++)
        {
            var c = AcpbrConsciousnessProjector.ProjectFromEns(v1, i, MakeEns(i), D, E, N);
            cs.Add(c); ps.Add(AcpbrPhysicsBeyondRealismProjector.Project(c, i, D, E, N));
        }
        var v5    = MovieComposerV5.Compose(v4, v1, cs, ps, D, E, N);
        var regen = AcpbrRegenStrategyPlanner.Plan(v5, cs, ps, D, E, N);
        var r     = AcpbrRenderInstructionTranslator.Translate(v5, ps, regen, D, E, N);
        var l     = AcpbrLightingDirectiveComposer.Compose(r, D, E, N);
        var f     = AcpbrWorldFogDirectiveComposer.Compose(r, D, E, N);
        return (r, l, f);
    }

    // ungated
    [Fact] public void Schema_Pinned()    => AcpbrBeatSceneAssemblyPacket.SchemaTag.Should().Be("cinema.acpbr.beat.scene.v1");
    [Fact] public void Namespace_Pinned() => AcpbrBeatSceneAssembler.Ns.Should().Be(Ns);
    [Fact] public void Reason_Format()    => AcpbrBeatSceneAssembler.Reason("x").Should().Be(Ns + "/x");

    // env-gated
    [Fact] public void Assemble_Verify_RoundTrip()
    {
        if (!Active) return;
        var (r, l, f) = BuildAll("film-scene-rt");
        var p = AcpbrBeatSceneAssembler.Assemble(r, l, f, D, E, N);
        AcpbrBeatSceneAssembler.Verify(p, E, N).Should().BeTrue();
        p.Scenes.Should().HaveCount((int)r.BeatCount);
        p.SourceRenderPacketHashHex.Should().Be(r.PacketHashBlake2bHex);
        p.SourceLightingPacketHashHex.Should().Be(l.PacketHashBlake2bHex);
        p.SourceFogPacketHashHex.Should().Be(f.PacketHashBlake2bHex);
    }

    [Fact] public void EveryScene_HasAlignedTriple()
    {
        if (!Active) return;
        var (r, l, f) = BuildAll("film-scene-align");
        var p = AcpbrBeatSceneAssembler.Assemble(r, l, f, D, E, N);
        for (int i = 0; i < p.Scenes.Count; i++)
        {
            p.Scenes[i].BeatId.Should().Be(i);
            p.Scenes[i].Render.BeatId.Should().Be(i);
            p.Scenes[i].Lighting.BeatId.Should().Be(i);
            p.Scenes[i].Fog.BeatId.Should().Be(i);
            p.Scenes[i].Lighting.Channels.Select(c => c.Role).Should().Equal("key", "fill", "rim");
        }
    }

    [Fact] public void Determinism_Replay()
    {
        if (!Active) return;
        var (r, l, f) = BuildAll("film-scene-det");
        var a = AcpbrBeatSceneAssembler.Assemble(r, l, f, D, E, N);
        var b = AcpbrBeatSceneAssembler.Assemble(r, l, f, D, E, N);
        b.PacketHashBlake2bHex.Should().Be(a.PacketHashBlake2bHex);
        b.SignatureHex.Should().Be(a.SignatureHex);
    }

    [Fact] public void Refuses_Null_Inputs()
    {
        if (!Active) return;
        var (r, l, f) = BuildAll("film-scene-null");
        ((Action)(() => AcpbrBeatSceneAssembler.Assemble(null!, l, f, D, E, N)))
            .Should().Throw<InvalidOperationException>().WithMessage("*render-null*");
        ((Action)(() => AcpbrBeatSceneAssembler.Assemble(r, null!, f, D, E, N)))
            .Should().Throw<InvalidOperationException>().WithMessage("*lighting-null*");
        ((Action)(() => AcpbrBeatSceneAssembler.Assemble(r, l, null!, D, E, N)))
            .Should().Throw<InvalidOperationException>().WithMessage("*fog-null*");
    }

    [Fact] public void Refuses_Mismatched_Source_Render()
    {
        if (!Active) return;
        var (r1, l1, f1) = BuildAll("film-scene-a");
        var (r2, _,  _ ) = BuildAll("film-scene-b");
        // lighting points at r1, but we substitute r2
        Action act = () => AcpbrBeatSceneAssembler.Assemble(r2, l1, f1, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*lighting-source-mismatch*");
    }

    [Fact] public void Refuses_Tampered_Render()
    {
        if (!Active) return;
        var (r, l, f) = BuildAll("film-scene-trender");
        var bad = r with { MovieId = r.MovieId + "-x" };
        Action act = () => AcpbrBeatSceneAssembler.Assemble(bad, l, f, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*render-unverified*");
    }

    [Fact] public void Verify_Rejects_Tampered_Scene_BeatId()
    {
        if (!Active) return;
        var (r, l, f) = BuildAll("film-scene-vrej");
        var p = AcpbrBeatSceneAssembler.Assemble(r, l, f, D, E, N);
        var s0 = p.Scenes[0] with { BeatId = 99 };
        var bad = p with { Scenes = p.Scenes.Select((s, i) => i == 0 ? s0 : s).ToList() };
        AcpbrBeatSceneAssembler.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void ReasonTrace_Mentions_All_Three_Sources()
    {
        if (!Active) return;
        var (r, l, f) = BuildAll("film-scene-reason");
        var p = AcpbrBeatSceneAssembler.Assemble(r, l, f, D, E, N);
        string joined = string.Join("|", p.ReasonTrace);
        joined.Should().Contain("render=");
        joined.Should().Contain("lighting=");
        joined.Should().Contain("fog=");
    }
}
