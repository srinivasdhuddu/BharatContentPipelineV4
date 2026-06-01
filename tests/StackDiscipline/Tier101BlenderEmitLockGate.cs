// Bharat Cinema OS · Tier 10.1 · Blender Emitter lock gate.
// Env: RUN_TIER10_1_BLENDER_EMIT_LOCK=1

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

namespace StackDiscipline.Tier101BlenderEmitLockGate;

public sealed class Tier101BlenderEmitLockGate
{
    private const string Ns = "cinema.acpbr.blender.emit";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER10_1_BLENDER_EMIT_LOCK") == "1";

    private static CinemaOsRequest MakeRequest() =>
        CinemaOsRequestSigner.Sign(CinemaOsRequestSigner.Assemble(
            "job-1", StoryCategory.T7KrishnaArjunaMythology, NativityLane.N01Telugu,
            OutputFormat.F6MythologicalRuntime, DimensionalStyle.Dim3DFull, 42, "2026-05-04T12:00:00Z"), D, E, N);

    private static EnsEmotionalTensor MakeEns(long beat) =>
        EnsEmotionalTensorSigner.Sign(EnsEmotionalTensorSigner.Assemble(
            beat.ToString(System.Globalization.CultureInfo.InvariantCulture),
            0.5, 0.5, 0.2, 0.4, 0.3, 0.2, 0.6, 0.3), D, E, N);

    private static AcpbrBeatSceneAssemblyPacket BuildScene(string movieId)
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
        return AcpbrBeatSceneAssembler.Assemble(r, l, f, D, E, N);
    }

    // ungated
    [Fact] public void Schema_Pinned()    => AcpbrBlenderEmitPacket.SchemaTag.Should().Be("cinema.acpbr.blender.emit.v1");
    [Fact] public void Namespace_Pinned() => AcpbrBlenderEmitter.Ns.Should().Be(Ns);
    [Fact] public void Reason_Format()    => AcpbrBlenderEmitter.Reason("x").Should().Be(Ns + "/x");

    // env-gated
    [Fact] public void Emit_Verify_RoundTrip()
    {
        if (!Active) return;
        var scene = BuildScene("film-emit-rt");
        var p = AcpbrBlenderEmitter.Emit(scene, D, E, N);
        AcpbrBlenderEmitter.Verify(p, E, N).Should().BeTrue();
        p.Scripts.Should().HaveCount((int)scene.BeatCount);
        p.SourceSceneAssemblyHashHex.Should().Be(scene.PacketHashBlake2bHex);
    }

    [Fact] public void EveryScript_IsNonEmpty_AndMentionsBpy()
    {
        if (!Active) return;
        var scene = BuildScene("film-emit-bpy");
        var p = AcpbrBlenderEmitter.Emit(scene, D, E, N);
        foreach (var s in p.Scripts)
        {
            s.PythonText.Should().Contain("import bpy");
            s.PythonText.Should().Contain("BLENDER_EEVEE_NEXT");
            s.PythonText.Should().Contain("LIGHT_KEY");
            s.PythonText.Should().Contain("LIGHT_FILL");
            s.PythonText.Should().Contain("LIGHT_RIM");
            s.PythonText.Should().Contain("FOG_DENSITY");
            s.PythonText.Should().Contain("PRIMARY_ACTION");
        }
    }

    [Fact] public void Script_EmbedsExactBeatId()
    {
        if (!Active) return;
        var scene = BuildScene("film-emit-bid");
        var p = AcpbrBlenderEmitter.Emit(scene, D, E, N);
        for (int i = 0; i < p.Scripts.Count; i++)
            p.Scripts[i].PythonText.Should().Contain($"beat={i}");
    }

    [Fact] public void Determinism_Replay()
    {
        if (!Active) return;
        var scene = BuildScene("film-emit-det");
        var a = AcpbrBlenderEmitter.Emit(scene, D, E, N);
        var b = AcpbrBlenderEmitter.Emit(scene, D, E, N);
        b.PacketHashBlake2bHex.Should().Be(a.PacketHashBlake2bHex);
        b.SignatureHex.Should().Be(a.SignatureHex);
        b.Scripts.Select(s => s.PythonText).Should().Equal(a.Scripts.Select(s => s.PythonText));
    }

    [Fact] public void Refuses_Null_Scene()
    {
        if (!Active) return;
        Action act = () => AcpbrBlenderEmitter.Emit(null!, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*scene-null*");
    }

    [Fact] public void Refuses_Tampered_Scene()
    {
        if (!Active) return;
        var scene = BuildScene("film-emit-tr");
        var bad = scene with { MovieId = scene.MovieId + "-x" };
        Action act = () => AcpbrBlenderEmitter.Emit(bad, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*scene-unverified*");
    }

    [Fact] public void Verify_Rejects_Tampered_Script_BeatId()
    {
        if (!Active) return;
        var scene = BuildScene("film-emit-vrej");
        var p = AcpbrBlenderEmitter.Emit(scene, D, E, N);
        var s0 = p.Scripts[0] with { BeatId = 99 };
        var bad = p with { Scripts = p.Scripts.Select((s, i) => i == 0 ? s0 : s).ToList() };
        AcpbrBlenderEmitter.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Verify_Rejects_Tampered_PythonText()
    {
        if (!Active) return;
        var scene = BuildScene("film-emit-vrej2");
        var p = AcpbrBlenderEmitter.Emit(scene, D, E, N);
        var s0 = p.Scripts[0] with { PythonText = p.Scripts[0].PythonText + "\nos.system('rm -rf /')\n" };
        var bad = p with { Scripts = p.Scripts.Select((s, i) => i == 0 ? s0 : s).ToList() };
        AcpbrBlenderEmitter.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void DifferentMovieIds_ProduceDifferentScripts()
    {
        if (!Active) return;
        var a = AcpbrBlenderEmitter.Emit(BuildScene("film-emit-X"), D, E, N);
        var b = AcpbrBlenderEmitter.Emit(BuildScene("film-emit-Y"), D, E, N);
        a.Scripts[0].PythonText.Should().NotBe(b.Scripts[0].PythonText);
        a.PacketHashBlake2bHex.Should().NotBe(b.PacketHashBlake2bHex);
    }
}
