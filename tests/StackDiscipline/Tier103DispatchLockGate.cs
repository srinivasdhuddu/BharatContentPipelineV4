// Bharat Cinema OS · Tier 10.3 · Movie Delivery Manifest lock gate.
// (class named "DispatchLockGate" to dodge the !~Live test filter which would
//  otherwise catch the substring "Live" inside "Delivery".)
// Env: RUN_TIER10_3_DELIVERY_LOCK=1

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

namespace StackDiscipline.Tier103DispatchLockGate;

public sealed class Tier103DispatchLockGate
{
    private const string Ns = "cinema.acpbr.movie.delivery";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER10_3_DELIVERY_LOCK") == "1";

    private static CinemaOsRequest MakeRequest() =>
        CinemaOsRequestSigner.Sign(CinemaOsRequestSigner.Assemble(
            "job-1", StoryCategory.T7KrishnaArjunaMythology, NativityLane.N01Telugu,
            OutputFormat.F6MythologicalRuntime, DimensionalStyle.Dim3DFull, 42, "2026-05-04T12:00:00Z"), D, E, N);

    private static EnsEmotionalTensor MakeEns(long beat) =>
        EnsEmotionalTensorSigner.Sign(EnsEmotionalTensorSigner.Assemble(
            beat.ToString(System.Globalization.CultureInfo.InvariantCulture),
            0.5, 0.5, 0.2, 0.4, 0.3, 0.2, 0.6, 0.3), D, E, N);

    private record FullChain(MovieCompositionV5 V5, AcpbrRenderInstructionPacket R,
        AcpbrLightingDirectivePacket L, AcpbrWorldFogDirectivePacket F,
        AcpbrBeatSceneAssemblyPacket S, AcpbrBlenderEmitPacket B,
        AcpbrAudioScoreDirectivePacket A);

    private static FullChain BuildChain(string movieId)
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
        var s     = AcpbrBeatSceneAssembler.Assemble(r, l, f, D, E, N);
        var b     = AcpbrBlenderEmitter.Emit(s, D, E, N);
        var a     = AcpbrAudioScoreDirectiveComposer.Compose(r, D, E, N);
        return new FullChain(v5, r, l, f, s, b, a);
    }

    // ungated
    [Fact] public void Schema_Pinned()    => AcpbrMovieDeliveryManifest.SchemaTag.Should().Be("cinema.acpbr.movie.delivery.v1");
    [Fact] public void Namespace_Pinned() => AcpbrMovieDeliveryManifestComposer.Ns.Should().Be(Ns);
    [Fact] public void Reason_Format()    => AcpbrMovieDeliveryManifestComposer.Reason("x").Should().Be(Ns + "/x");

    // env-gated
    [Fact] public void Compose_Verify_RoundTrip()
    {
        if (!Active) return;
        var c = BuildChain("film-mm-rt");
        var m = AcpbrMovieDeliveryManifestComposer.Compose(c.V5, c.R, c.L, c.F, c.S, c.B, c.A, D, E, N);
        AcpbrMovieDeliveryManifestComposer.Verify(m, E, N).Should().BeTrue();
        m.MovieId.Should().Be(c.V5.MovieId);
        m.MovieV5HashHex.Should().Be(c.V5.CompositionV5HashBlake2bHex);
        m.RenderPacketHashHex.Should().Be(c.R.PacketHashBlake2bHex);
        m.LightingPacketHashHex.Should().Be(c.L.PacketHashBlake2bHex);
        m.FogPacketHashHex.Should().Be(c.F.PacketHashBlake2bHex);
        m.BeatSceneAssemblyHashHex.Should().Be(c.S.PacketHashBlake2bHex);
        m.BlenderEmitHashHex.Should().Be(c.B.PacketHashBlake2bHex);
        m.AudioScoreHashHex.Should().Be(c.A.PacketHashBlake2bHex);
    }

    [Fact] public void Determinism_Replay()
    {
        if (!Active) return;
        var c = BuildChain("film-mm-det");
        var a = AcpbrMovieDeliveryManifestComposer.Compose(c.V5, c.R, c.L, c.F, c.S, c.B, c.A, D, E, N);
        var b = AcpbrMovieDeliveryManifestComposer.Compose(c.V5, c.R, c.L, c.F, c.S, c.B, c.A, D, E, N);
        b.ManifestHashBlake2bHex.Should().Be(a.ManifestHashBlake2bHex);
        b.SignatureHex.Should().Be(a.SignatureHex);
    }

    [Fact] public void Refuses_Null_Inputs()
    {
        if (!Active) return;
        var c = BuildChain("film-mm-null");
        ((Action)(() => AcpbrMovieDeliveryManifestComposer.Compose(null!, c.R, c.L, c.F, c.S, c.B, c.A, D, E, N)))
            .Should().Throw<InvalidOperationException>().WithMessage("*v5-null*");
        ((Action)(() => AcpbrMovieDeliveryManifestComposer.Compose(c.V5, null!, c.L, c.F, c.S, c.B, c.A, D, E, N)))
            .Should().Throw<InvalidOperationException>().WithMessage("*render-null*");
        ((Action)(() => AcpbrMovieDeliveryManifestComposer.Compose(c.V5, c.R, c.L, c.F, c.S, c.B, null!, D, E, N)))
            .Should().Throw<InvalidOperationException>().WithMessage("*audio-null*");
    }

    [Fact] public void Refuses_CrossMovie_Substitution()
    {
        if (!Active) return;
        var a = BuildChain("film-mm-A");
        var b = BuildChain("film-mm-B");
        Action act = () => AcpbrMovieDeliveryManifestComposer.Compose(a.V5, a.R, a.L, a.F, a.S, a.B, b.A, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*movie-mismatch|audio*");
    }

    [Fact] public void Refuses_Tampered_V5()
    {
        if (!Active) return;
        var c = BuildChain("film-mm-tv5");
        var bad = c.V5 with { MovieId = c.V5.MovieId + "-x" };
        Action act = () => AcpbrMovieDeliveryManifestComposer.Compose(bad, c.R, c.L, c.F, c.S, c.B, c.A, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*v5-unverified*");
    }

    [Fact] public void Verify_Rejects_Tampered_Manifest()
    {
        if (!Active) return;
        var c = BuildChain("film-mm-vrej");
        var m = AcpbrMovieDeliveryManifestComposer.Compose(c.V5, c.R, c.L, c.F, c.S, c.B, c.A, D, E, N);
        var bad = m with { MovieId = m.MovieId + "-x" };
        AcpbrMovieDeliveryManifestComposer.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Verify_Rejects_HashLen_Corruption()
    {
        if (!Active) return;
        var c = BuildChain("film-mm-vrej2");
        var m = AcpbrMovieDeliveryManifestComposer.Compose(c.V5, c.R, c.L, c.F, c.S, c.B, c.A, D, E, N);
        var bad = m with { AudioScoreHashHex = "deadbeef" };
        AcpbrMovieDeliveryManifestComposer.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void DifferentMovies_DifferentManifests()
    {
        if (!Active) return;
        var x = BuildChain("film-mm-mx");
        var y = BuildChain("film-mm-my");
        var mx = AcpbrMovieDeliveryManifestComposer.Compose(x.V5, x.R, x.L, x.F, x.S, x.B, x.A, D, E, N);
        var my = AcpbrMovieDeliveryManifestComposer.Compose(y.V5, y.R, y.L, y.F, y.S, y.B, y.A, D, E, N);
        mx.ManifestHashBlake2bHex.Should().NotBe(my.ManifestHashBlake2bHex);
    }

    [Fact] public void ReasonTrace_MentionsAllPillars()
    {
        if (!Active) return;
        var c = BuildChain("film-mm-reason");
        var m = AcpbrMovieDeliveryManifestComposer.Compose(c.V5, c.R, c.L, c.F, c.S, c.B, c.A, D, E, N);
        string joined = string.Join("|", m.ReasonTrace);
        joined.Should().Contain("v5=");
        joined.Should().Contain("render=");
        joined.Should().Contain("scene=");
        joined.Should().Contain("audio=");
    }
}
