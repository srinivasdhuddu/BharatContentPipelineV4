// Bharat Cinema OS · Tier 8.4 · Movie V5 — V4 + ACPBR triple lock gate.
// Env: RUN_TIER8_4_MOVIE_V5_LOCK=1
// Proves Movie V5 carries the per-beat consciousness + physics arrays as
// first-class signed structure, with full chain verification.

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

namespace StackDiscipline.Tier84MovieV5LockGate;

public sealed class Tier84MovieV5LockGate
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER8_4_MOVIE_V5_LOCK") == "1";

    private static CinemaOsRequest MakeRequest(NativityLane lane = NativityLane.N01Telugu) =>
        CinemaOsRequestSigner.Sign(
            CinemaOsRequestSigner.Assemble(
                jobId:  "job-1",
                story:  StoryCategory.T7KrishnaArjunaMythology,
                lane:   lane,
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

    private record Built(MovieCompositionV4 V4, MovieComposition V1,
        IReadOnlyList<AcpbrAudienceConsciousnessTensor> Cs,
        IReadOnlyList<AcpbrPhysicsBeyondRealismField> Ps);

    private static Built BuildAll(string movieId, NativityLane lane = NativityLane.N01Telugu,
        Func<long, EnsEmotionalTensor>? ensFor = null)
    {
        var req  = MakeRequest(lane);
        var plan = UpcPerformancePlanCompiler.Compile(req, D, E, N);
        var v1   = MovieFixtureHelper.BuildV1(movieId, D, E, N);
        var v2   = MovieFixtureHelper.BuildV2(movieId, D, E, N);
        var v3   = MovieComposerV3.Compose(movieId, v2, req, plan, D, E, N);
        var pkt  = PleGrammarAuditor.Audit(req.NativityLane, D, E, N);
        var v4   = MovieComposerV4.Compose(v3, req, pkt, D, E, N);
        // Note: v2 and v3 chain through their own MovieFixtureHelper.BuildV1
        // call. We need to use the SAME v1 the V5 binds to. Re-derive a
        // matching v1 via the helper which is deterministic for the same id.
        // (BuildV1 is deterministic — same movieId yields same hash.)

        ensFor ??= b => MakeEns(b);
        var cs = new List<AcpbrAudienceConsciousnessTensor>((int)v1.BeatCount);
        var ps = new List<AcpbrPhysicsBeyondRealismField>((int)v1.BeatCount);
        for (int i = 0; i < v1.BeatCount; i++)
        {
            var ens = ensFor(i);
            var c = AcpbrConsciousnessProjector.ProjectFromEns(v1, i, ens, D, E, N);
            var p = AcpbrPhysicsBeyondRealismProjector.Project(c, i, D, E, N);
            cs.Add(c);
            ps.Add(p);
        }
        return new Built(v4, v1, cs, ps);
    }

    // ---------- ungated structural pins ----------

    [Fact] public void Schema_Pinned()
    {
        MovieCompositionV5.SchemaTag.Should().Be("cinema.movie.composition.v5");
        MovieCompositionV5.MinReasonTraceCount.Should().Be(5);
        MovieCompositionV5.HashHexBytes.Should().Be(64);
    }

    [Fact] public void Namespace_Pinned() => MovieComposerV5.Ns.Should().Be("cinema.movie.composition.v5");

    [Fact] public void Reason_Format_Pinned() => MovieComposerV5.Reason("x").Should().Be("cinema.movie.composition.v5/x");

    // ---------- env-gated facts ----------

    [Fact] public void V5_Compose_Verify_RoundTrip()
    {
        if (!Active) return;
        var b = BuildAll("film-rt");
        var v5 = MovieComposerV5.Compose(b.V4, b.V1, b.Cs, b.Ps, D, E, N);
        MovieComposerV5.Verify(v5, E, N).Should().BeTrue();
        v5.MovieId.Should().Be("film-rt");
        v5.BeatCount.Should().Be(b.V1.BeatCount);
        v5.V4CompositionHashHex.Should().Be(b.V4.CompositionV4HashBlake2bHex);
        v5.SourceV1MovieHashHex.Should().Be(b.V1.CompositionHashBlake2bHex);
        v5.AcpbrConsciousnessHashes.Should().HaveCount((int)b.V1.BeatCount);
        v5.AcpbrPhysicsHashes.Should().HaveCount((int)b.V1.BeatCount);
        v5.DominantChannelArc.Should().HaveCount((int)b.V1.BeatCount);
    }

    [Fact] public void V5_DominantArc_Matches_Per_Beat_Consciousness()
    {
        if (!Active) return;
        var b = BuildAll("film-arc");
        var v5 = MovieComposerV5.Compose(b.V4, b.V1, b.Cs, b.Ps, D, E, N);
        for (int i = 0; i < b.Cs.Count; i++)
            v5.DominantChannelArc[i].Should().Be(b.Cs[i].DominantChannelName);
    }

    [Fact] public void V5_Determinism()
    {
        if (!Active) return;
        var b = BuildAll("film-det");
        var a = MovieComposerV5.Compose(b.V4, b.V1, b.Cs, b.Ps, D, E, N);
        var c = MovieComposerV5.Compose(b.V4, b.V1, b.Cs, b.Ps, D, E, N);
        c.CompositionV5HashBlake2bHex.Should().Be(a.CompositionV5HashBlake2bHex);
        c.SignatureHex.Should().Be(a.SignatureHex);
    }

    [Fact] public void V5_Refuses_Null_V4()
    {
        if (!Active) return;
        var b = BuildAll("film-nv4");
        Action act = () => MovieComposerV5.Compose(null!, b.V1, b.Cs, b.Ps, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*v4-null*");
    }

    [Fact] public void V5_Refuses_Null_V1()
    {
        if (!Active) return;
        var b = BuildAll("film-nv1");
        Action act = () => MovieComposerV5.Compose(b.V4, null!, b.Cs, b.Ps, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*v1-null*");
    }

    [Fact] public void V5_Refuses_Tampered_V4()
    {
        if (!Active) return;
        var b = BuildAll("film-tv4");
        var bad = b.V4 with { MovieId = b.V4.MovieId + "-x" };
        Action act = () => MovieComposerV5.Compose(bad, b.V1, b.Cs, b.Ps, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*v4-unverified*");
    }

    [Fact] public void V5_Refuses_MovieId_Mismatch()
    {
        if (!Active) return;
        var b1 = BuildAll("film-mid-a");
        var b2 = BuildAll("film-mid-b");
        Action act = () => MovieComposerV5.Compose(b1.V4, b2.V1, b1.Cs, b1.Ps, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*movie-id-mismatch*");
    }

    [Fact] public void V5_Refuses_Consciousness_Count_Mismatch()
    {
        if (!Active) return;
        var b = BuildAll("film-cc");
        var shortCs = b.Cs.Take(b.Cs.Count - 1).ToList();
        Action act = () => MovieComposerV5.Compose(b.V4, b.V1, shortCs, b.Ps, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*consciousness-count-mismatch*");
    }

    [Fact] public void V5_Refuses_Physics_Count_Mismatch()
    {
        if (!Active) return;
        var b = BuildAll("film-pc");
        var shortPs = b.Ps.Take(b.Ps.Count - 1).ToList();
        Action act = () => MovieComposerV5.Compose(b.V4, b.V1, b.Cs, shortPs, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*physics-count-mismatch*");
    }

    [Fact] public void V5_Refuses_Consciousness_Beat_Misalign()
    {
        if (!Active) return;
        var b = BuildAll("film-cb");
        // Build a consciousness for beat 1 and shove it into slot 0.
        var swapped = b.Cs.ToList();
        swapped[0] = b.Cs[1];
        Action act = () => MovieComposerV5.Compose(b.V4, b.V1, swapped, b.Ps, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*consciousness-beat-misalign*");
    }

    [Fact] public void V5_Refuses_Physics_Consciousness_Mismatch()
    {
        if (!Active) return;
        var b   = BuildAll("film-pcm");
        var b2  = BuildAll("film-pcm2");
        // physics from film-pcm2 carries SourceConsciousnessHashHex of b2.Cs,
        // not b.Cs — so beat-0 of b2's physics array (correct shape, wrong binding)
        // will fail the consciousness-hash check, throws physics-consciousness-mismatch.
        var spliced = b.Ps.ToList();
        spliced[0] = b2.Ps[0];
        Action act = () => MovieComposerV5.Compose(b.V4, b.V1, b.Cs, spliced, D, E, N);
        // Either physics-unverified (if hash chain breaks on verify) or
        // physics-consciousness-mismatch — both are valid fail-closed signals.
        act.Should().Throw<InvalidOperationException>()
           .Where(ex => ex.Message.Contains("physics-consciousness-mismatch")
                     || ex.Message.Contains("physics-unverified"));
    }

    [Fact] public void V5_Refuses_Consciousness_Movie_Mismatch()
    {
        if (!Active) return;
        var b   = BuildAll("film-cmm");
        var b2  = BuildAll("film-cmm2");
        var spliced = b.Cs.ToList();
        spliced[0] = b2.Cs[0]; // belongs to b2.V1, not b.V1
        var newPs   = b.Ps.ToList();
        // Need physics that points to the spliced consciousness so we get past
        // physics-consciousness-mismatch and hit consciousness-movie-mismatch.
        newPs[0] = AcpbrPhysicsBeyondRealismProjector.Project(spliced[0], 0, D, E, N);
        Action act = () => MovieComposerV5.Compose(b.V4, b.V1, spliced, newPs, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("*consciousness-movie-mismatch*");
    }

    [Fact] public void V5_Different_Movies_Different_Hash()
    {
        if (!Active) return;
        var a = BuildAll("film-A");
        var b = BuildAll("film-B");
        var va = MovieComposerV5.Compose(a.V4, a.V1, a.Cs, a.Ps, D, E, N);
        var vb = MovieComposerV5.Compose(b.V4, b.V1, b.Cs, b.Ps, D, E, N);
        vb.CompositionV5HashBlake2bHex.Should().NotBe(va.CompositionV5HashBlake2bHex);
    }

    [Fact] public void V5_Different_ENS_Different_DominantArc()
    {
        if (!Active) return;
        // Trajectory A: all-devotional ENS (high awe + divinity + intimacy)
        var a = BuildAll("film-devo", ensFor: i => MakeEns(i, 0.10, 0.90, 0.05, 0.90, 0.95, 0.05, 0.50, 0.05));
        // Trajectory B: all-terror ENS (high tension + fear + war-pressure, low hope)
        var b = BuildAll("film-terror", ensFor: i => MakeEns(i, 0.95, 0.05, 0.10, 0.05, 0.05, 0.95, 0.05, 0.90));
        var va = MovieComposerV5.Compose(a.V4, a.V1, a.Cs, a.Ps, D, E, N);
        var vb = MovieComposerV5.Compose(b.V4, b.V1, b.Cs, b.Ps, D, E, N);
        // The dominant arcs must differ — devotional → surrender/empathy/awe cluster;
        // terror → fear/suspense/attention cluster.
        va.DominantChannelArc.Should().NotEqual(vb.DominantChannelArc);
    }

    [Fact] public void V5_Verify_Rejects_Tamper()
    {
        if (!Active) return;
        var b  = BuildAll("film-tamp");
        var v5 = MovieComposerV5.Compose(b.V4, b.V1, b.Cs, b.Ps, D, E, N);
        var bad = v5 with { MovieId = v5.MovieId + "-x" };
        MovieComposerV5.Verify(bad, E, N).Should().BeFalse();
    }
}
