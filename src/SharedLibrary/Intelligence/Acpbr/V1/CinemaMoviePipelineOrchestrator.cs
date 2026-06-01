// Bharat Cinema OS · Tier 10.4 · Cinema Movie Pipeline Orchestrator.
// Single entry point that takes (CinemaOsRequest, ENS per beat) and produces
// the fully signed AcpbrMovieDeliveryManifest, running every intermediate
// signing step internally. This is the "make a movie" API.

using System;
using System.Collections.Generic;
using System.Numerics;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Movie.V1;
using SharedLibrary.Intelligence.Movie.V2;
using SharedLibrary.Intelligence.Movie.V3;
using SharedLibrary.Intelligence.Movie.V4;
using SharedLibrary.Intelligence.Movie.V5;
using SharedLibrary.Intelligence.Ple.V1;
using SharedLibrary.Intelligence.Upc.V1.Compile;

namespace SharedLibrary.Intelligence.Acpbr.V1;

public sealed record CinemaMoviePipelineResult(
    AcpbrMovieDeliveryManifest        Manifest,
    MovieCompositionV5                V5,
    AcpbrRenderInstructionPacket      Render,
    AcpbrLightingDirectivePacket      Lighting,
    AcpbrWorldFogDirectivePacket      Fog,
    AcpbrBeatSceneAssemblyPacket      Scene,
    AcpbrBlenderEmitPacket            Blender,
    AcpbrAudioScoreDirectivePacket    Audio);

public static class CinemaMoviePipelineOrchestrator
{
    public const string Ns = "cinema.pipeline.orchestrator";

    public static CinemaMoviePipelineResult ComposeFromV2(
        string                             movieId,
        MovieComposition                   v1,
        MovieCompositionV2                 v2,
        CinemaOsRequest                    request,
        IReadOnlyList<EnsEmotionalTensor>  ensPerBeat,
        BigInteger d, BigInteger eExp, BigInteger n)
    {
        if (string.IsNullOrWhiteSpace(movieId))
            throw new InvalidOperationException(Reason("movie-id-blank"));
        if (v1 is null)      throw new InvalidOperationException(Reason("v1-null"));
        if (v2 is null)      throw new InvalidOperationException(Reason("v2-null"));
        if (request is null) throw new InvalidOperationException(Reason("request-null"));
        if (ensPerBeat is null || ensPerBeat.Count == 0)
            throw new InvalidOperationException(Reason("ens-sequence-empty"));
        if (!CinemaOsRequestSigner.Verify(request, eExp, n))
            throw new InvalidOperationException(Reason("request-unverified"));
        if (ensPerBeat.Count != v1.BeatCount)
            throw new InvalidOperationException(
                Reason($"ens-count-mismatch|got={ensPerBeat.Count}|expect={v1.BeatCount}"));

        var plan = UpcPerformancePlanCompiler.Compile(request, d, eExp, n);
        var v3   = MovieComposerV3.Compose(movieId, v2, request, plan, d, eExp, n);
        var pkt  = PleGrammarAuditor.Audit(request.NativityLane, d, eExp, n);
        var v4   = MovieComposerV4.Compose(v3, request, pkt, d, eExp, n);

        var consciousness = new List<AcpbrAudienceConsciousnessTensor>((int)v1.BeatCount);
        var physics       = new List<AcpbrPhysicsBeyondRealismField>((int)v1.BeatCount);
        for (int i = 0; i < v1.BeatCount; i++)
        {
            var ens = ensPerBeat[i] ?? throw new InvalidOperationException(Reason($"ens-null|beat={i}"));
            var c   = AcpbrConsciousnessProjector.ProjectFromEns(v1, i, ens, d, eExp, n);
            consciousness.Add(c);
            physics.Add(AcpbrPhysicsBeyondRealismProjector.Project(c, i, d, eExp, n));
        }

        var v5    = MovieComposerV5.Compose(v4, v1, consciousness, physics, d, eExp, n);
        var regen = AcpbrRegenStrategyPlanner.Plan(v5, consciousness, physics, d, eExp, n);
        var r     = AcpbrRenderInstructionTranslator.Translate(v5, physics, regen, d, eExp, n);
        var l     = AcpbrLightingDirectiveComposer.Compose(r, d, eExp, n);
        var f     = AcpbrWorldFogDirectiveComposer.Compose(r, d, eExp, n);
        var s     = AcpbrBeatSceneAssembler.Assemble(r, l, f, d, eExp, n);
        var b     = AcpbrBlenderEmitter.Emit(s, d, eExp, n);
        var a     = AcpbrAudioScoreDirectiveComposer.Compose(r, d, eExp, n);
        var m     = AcpbrMovieDeliveryManifestComposer.Compose(v5, r, l, f, s, b, a, d, eExp, n);

        return new CinemaMoviePipelineResult(m, v5, r, l, f, s, b, a);
    }

    public static string Reason(string detail) => $"{Ns}/{detail}";
}
