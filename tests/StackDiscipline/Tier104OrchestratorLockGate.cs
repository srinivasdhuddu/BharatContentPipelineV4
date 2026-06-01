// Bharat Cinema OS · Tier 10.4 · Cinema Movie Pipeline Orchestrator lock gate.
// Env: RUN_TIER10_4_ORCHESTRATOR_LOCK=1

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
using Xunit;

namespace StackDiscipline.Tier104OrchestratorLockGate;

public sealed class Tier104OrchestratorLockGate
{
    private const string Ns = "cinema.pipeline.orchestrator";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER10_4_ORCHESTRATOR_LOCK") == "1";

    private static CinemaOsRequest MakeRequest() =>
        CinemaOsRequestSigner.Sign(CinemaOsRequestSigner.Assemble(
            "job-1", StoryCategory.T7KrishnaArjunaMythology, NativityLane.N01Telugu,
            OutputFormat.F6MythologicalRuntime, DimensionalStyle.Dim3DFull, 42, "2026-05-04T12:00:00Z"), D, E, N);

    private static EnsEmotionalTensor MakeEns(long beat) =>
        EnsEmotionalTensorSigner.Sign(EnsEmotionalTensorSigner.Assemble(
            beat.ToString(System.Globalization.CultureInfo.InvariantCulture),
            0.5, 0.5, 0.2, 0.4, 0.3, 0.2, 0.6, 0.3), D, E, N);

    private static (MovieComposition v1, MovieCompositionV2 v2, CinemaOsRequest req, List<EnsEmotionalTensor> ens) Inputs(string movieId)
    {
        var req = MakeRequest();
        var v1  = MovieFixtureHelper.BuildV1(movieId, D, E, N);
        var v2  = MovieFixtureHelper.BuildV2(movieId, D, E, N);
        var ens = new List<EnsEmotionalTensor>((int)v1.BeatCount);
        for (int i = 0; i < v1.BeatCount; i++) ens.Add(MakeEns(i));
        return (v1, v2, req, ens);
    }

    // ungated
    [Fact] public void Namespace_Pinned() => CinemaMoviePipelineOrchestrator.Ns.Should().Be(Ns);
    [Fact] public void Reason_Format()    => CinemaMoviePipelineOrchestrator.Reason("x").Should().Be(Ns + "/x");

    // env-gated
    [Fact] public void Orchestrate_Produces_Verified_Manifest_AndAllPackets()
    {
        if (!Active) return;
        var (v1, v2, req, ens) = Inputs("film-orch-rt");
        var r = CinemaMoviePipelineOrchestrator.ComposeFromV2("film-orch-rt", v1, v2, req, ens, D, E, N);
        r.Should().NotBeNull();
        AcpbrMovieDeliveryManifestComposer.Verify(r.Manifest, E, N).Should().BeTrue();
        // Manifest hashes match individual packet hashes
        r.Manifest.RenderPacketHashHex.Should().Be(r.Render.PacketHashBlake2bHex);
        r.Manifest.LightingPacketHashHex.Should().Be(r.Lighting.PacketHashBlake2bHex);
        r.Manifest.FogPacketHashHex.Should().Be(r.Fog.PacketHashBlake2bHex);
        r.Manifest.BeatSceneAssemblyHashHex.Should().Be(r.Scene.PacketHashBlake2bHex);
        r.Manifest.BlenderEmitHashHex.Should().Be(r.Blender.PacketHashBlake2bHex);
        r.Manifest.AudioScoreHashHex.Should().Be(r.Audio.PacketHashBlake2bHex);
        r.Manifest.MovieV5HashHex.Should().Be(r.V5.CompositionV5HashBlake2bHex);
    }

    [Fact] public void Determinism_Replay()
    {
        if (!Active) return;
        var (v1, v2, req, ens) = Inputs("film-orch-det");
        var a = CinemaMoviePipelineOrchestrator.ComposeFromV2("film-orch-det", v1, v2, req, ens, D, E, N);
        var b = CinemaMoviePipelineOrchestrator.ComposeFromV2("film-orch-det", v1, v2, req, ens, D, E, N);
        b.Manifest.ManifestHashBlake2bHex.Should().Be(a.Manifest.ManifestHashBlake2bHex);
        b.Manifest.SignatureHex.Should().Be(a.Manifest.SignatureHex);
    }

    [Fact] public void Refuses_BlankMovieId()
    {
        if (!Active) return;
        var (v1, v2, req, ens) = Inputs("film-orch-blank");
        Action act = () => CinemaMoviePipelineOrchestrator.ComposeFromV2("  ", v1, v2, req, ens, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*movie-id-blank*");
    }

    [Fact] public void Refuses_NullV1V2_Request_EnsEmpty()
    {
        if (!Active) return;
        var (v1, v2, req, ens) = Inputs("film-orch-null");
        ((Action)(() => CinemaMoviePipelineOrchestrator.ComposeFromV2("x", null!, v2, req, ens, D, E, N)))
            .Should().Throw<InvalidOperationException>().WithMessage("*v1-null*");
        ((Action)(() => CinemaMoviePipelineOrchestrator.ComposeFromV2("x", v1, null!, req, ens, D, E, N)))
            .Should().Throw<InvalidOperationException>().WithMessage("*v2-null*");
        ((Action)(() => CinemaMoviePipelineOrchestrator.ComposeFromV2("x", v1, v2, null!, ens, D, E, N)))
            .Should().Throw<InvalidOperationException>().WithMessage("*request-null*");
        ((Action)(() => CinemaMoviePipelineOrchestrator.ComposeFromV2("x", v1, v2, req, new List<EnsEmotionalTensor>(), D, E, N)))
            .Should().Throw<InvalidOperationException>().WithMessage("*ens-sequence-empty*");
    }

    [Fact] public void Refuses_Tampered_Request()
    {
        if (!Active) return;
        var (v1, v2, req, ens) = Inputs("film-orch-treq");
        var bad = req with { JobId = req.JobId + "-x" };
        Action act = () => CinemaMoviePipelineOrchestrator.ComposeFromV2("film-orch-treq", v1, v2, bad, ens, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*request-unverified*");
    }

    [Fact] public void Refuses_EnsCount_Mismatch()
    {
        if (!Active) return;
        var (v1, v2, req, ens) = Inputs("film-orch-encount");
        var shorter = ens.Take(ens.Count - 1).ToList();
        Action act = () => CinemaMoviePipelineOrchestrator.ComposeFromV2("film-orch-encount", v1, v2, req, shorter, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*ens-count-mismatch*");
    }

    [Fact] public void Refuses_NullEnsElement()
    {
        if (!Active) return;
        var (v1, v2, req, ens) = Inputs("film-orch-enullel");
        var withNull = new List<EnsEmotionalTensor>(ens);
        withNull[0] = null!;
        Action act = () => CinemaMoviePipelineOrchestrator.ComposeFromV2("film-orch-enullel", v1, v2, req, withNull, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*ens-null|beat=0*");
    }

    [Fact] public void OrchestratorOutput_Matches_HandwiredChain()
    {
        if (!Active) return;
        var (v1, v2, req, ens) = Inputs("film-orch-cmp");
        var orch = CinemaMoviePipelineOrchestrator.ComposeFromV2("film-orch-cmp", v1, v2, req, ens, D, E, N);

        // Hand-wired equivalent chain (must produce identical manifest hash)
        var plan = SharedLibrary.Intelligence.Upc.V1.Compile.UpcPerformancePlanCompiler.Compile(req, D, E, N);
        var v3   = SharedLibrary.Intelligence.Movie.V3.MovieComposerV3.Compose("film-orch-cmp", v2, req, plan, D, E, N);
        var pkt  = SharedLibrary.Intelligence.Ple.V1.PleGrammarAuditor.Audit(req.NativityLane, D, E, N);
        var v4   = SharedLibrary.Intelligence.Movie.V4.MovieComposerV4.Compose(v3, req, pkt, D, E, N);
        var cs = new List<AcpbrAudienceConsciousnessTensor>();
        var ps = new List<AcpbrPhysicsBeyondRealismField>();
        for (int i = 0; i < v1.BeatCount; i++)
        {
            var c = AcpbrConsciousnessProjector.ProjectFromEns(v1, i, ens[i], D, E, N);
            cs.Add(c); ps.Add(AcpbrPhysicsBeyondRealismProjector.Project(c, i, D, E, N));
        }
        var v5    = SharedLibrary.Intelligence.Movie.V5.MovieComposerV5.Compose(v4, v1, cs, ps, D, E, N);
        var regen = AcpbrRegenStrategyPlanner.Plan(v5, cs, ps, D, E, N);
        var r     = AcpbrRenderInstructionTranslator.Translate(v5, ps, regen, D, E, N);
        var l     = AcpbrLightingDirectiveComposer.Compose(r, D, E, N);
        var f     = AcpbrWorldFogDirectiveComposer.Compose(r, D, E, N);
        var s     = AcpbrBeatSceneAssembler.Assemble(r, l, f, D, E, N);
        var b     = AcpbrBlenderEmitter.Emit(s, D, E, N);
        var a     = AcpbrAudioScoreDirectiveComposer.Compose(r, D, E, N);
        var m     = AcpbrMovieDeliveryManifestComposer.Compose(v5, r, l, f, s, b, a, D, E, N);

        orch.Manifest.ManifestHashBlake2bHex.Should().Be(m.ManifestHashBlake2bHex);
    }
}
