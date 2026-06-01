// Bharat Cinema OS · Tier 7.4 · Universal Movie V3 lock gate.
// Proves V3 architecture generalizes beyond film#1 — same heart-binding
// works for arbitrary MovieId values (film1, film2, ramayana-ep1, …).
// Env: RUN_TIER7_4_MOVIE_V3_LOCK=1

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Movie.V2;
using SharedLibrary.Intelligence.Movie.V3;
using SharedLibrary.Intelligence.Upc.V1.Compile;
using Xunit;

namespace StackDiscipline.Tier74MovieV3LockGate;

public sealed class Tier74MovieV3LockGate
{
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER7_4_MOVIE_V3_LOCK") == "1";

    private static CinemaOsRequest MakeRequest(string jobId = "job-1", long seed = 42) =>
        CinemaOsRequestSigner.Sign(
            CinemaOsRequestSigner.Assemble(
                jobId:  jobId,
                story:  StoryCategory.T7KrishnaArjunaMythology,
                lane:   NativityLane.N01Telugu,
                format: OutputFormat.F6MythologicalRuntime,
                dim:    DimensionalStyle.Dim3DFull,
                seed:   seed,
                utcIso: "2026-05-04T12:00:00Z"),
            D, E, N);

    private static UpcCompiledPerformancePlan MakePlan(CinemaOsRequest r) =>
        UpcPerformancePlanCompiler.Compile(r, D, E, N);

    private static MovieCompositionV2 BuildV2(string movieId) =>
        StackDiscipline.MovieFixtureHelper.BuildV2(movieId, D, E, N);

    // ---------- ungated structural pins ----------

    [Fact] public void Schema_Pinned()
    {
        MovieCompositionV3.SchemaTag.Should().Be("cinema.movie.composition.v3");
        MovieCompositionV3.MinReasonTraceCount.Should().Be(5);
        MovieCompositionV3.HashHexBytes.Should().Be(64);
    }

    [Fact] public void Namespace_Pinned()
    {
        MovieComposerV3.Ns.Should().Be("cinema.movie.composition.v3");
    }

    [Fact] public void Reason_Format_Pinned()
    {
        MovieComposerV3.Reason("x").Should().Be("cinema.movie.composition.v3/x");
    }

    // ---------- env-gated facts ----------

    [Fact] public void Universal_Compose_Verify_RoundTrip_ArbitraryId()
    {
        if (!Active) return;
        var req = MakeRequest();
        var plan = MakePlan(req);
        foreach (var id in new[] { "film1", "film2", "ramayana-ep1", "krishna-leela-001", "short-42" })
        {
            var v2 = BuildV2(id);
            var v3 = MovieComposerV3.Compose(id, v2, req, plan, D, E, N);
            MovieComposerV3.Verify(v3, E, N).Should().BeTrue();
            v3.MovieId.Should().Be(id);
        }
    }

    [Fact] public void Different_MovieIds_Yield_Different_Hashes()
    {
        if (!Active) return;
        var req = MakeRequest();
        var plan = MakePlan(req);
        var a = MovieComposerV3.Compose("film1", BuildV2("film1"), req, plan, D, E, N);
        var b = MovieComposerV3.Compose("film2", BuildV2("film2"), req, plan, D, E, N);
        b.CompositionV3HashBlake2bHex.Should().NotBe(a.CompositionV3HashBlake2bHex);
        b.SignatureHex.Should().NotBe(a.SignatureHex);
    }

    [Fact] public void Refuses_MovieId_V2_Mismatch()
    {
        if (!Active) return;
        var req = MakeRequest();
        var plan = MakePlan(req);
        var v2 = BuildV2("film1");
        Action act = () => MovieComposerV3.Compose("film2", v2, req, plan, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*movie-id-v2-mismatch*");
    }

    [Fact] public void Refuses_Empty_MovieId()
    {
        if (!Active) return;
        var req = MakeRequest();
        var plan = MakePlan(req);
        var v2 = BuildV2("film1");
        Action act = () => MovieComposerV3.Compose("   ", v2, req, plan, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*movie-id-empty*");
    }

    [Fact] public void Refuses_Plan_From_Different_Request()
    {
        if (!Active) return;
        var reqA  = MakeRequest("job-A", 100);
        var reqB  = MakeRequest("job-B", 200);
        var planB = MakePlan(reqB);
        var v2 = BuildV2("film1");
        Action act = () => MovieComposerV3.Compose("film1", v2, reqA, planB, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*plan-source-request-mismatch*");
    }

    [Fact] public void Refuses_Tampered_V2()
    {
        if (!Active) return;
        var req = MakeRequest();
        var plan = MakePlan(req);
        var v2 = BuildV2("film1");
        var bad = v2 with { MovieId = "film1-tampered" };
        Action act = () => MovieComposerV3.Compose("film1-tampered", bad, req, plan, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*v2-unverified*");
    }

    [Fact] public void Refuses_Tampered_Request()
    {
        if (!Active) return;
        var req = MakeRequest();
        var plan = MakePlan(req);
        var v2 = BuildV2("film1");
        var tampered = req with { JobId = req.JobId + "X" };
        Action act = () => MovieComposerV3.Compose("film1", v2, tampered, plan, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*request-unverified*");
    }

    [Fact] public void Refuses_Tampered_Plan()
    {
        if (!Active) return;
        var req = MakeRequest();
        var plan = MakePlan(req);
        var v2 = BuildV2("film1");
        var bad = plan with { CompileHashBlake2b = new string('0', 64) };
        Action act = () => MovieComposerV3.Compose("film1", v2, req, bad, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*plan-unverified*");
    }

    [Fact] public void Determinism_Across_Recomposes()
    {
        if (!Active) return;
        var req = MakeRequest();
        var plan = MakePlan(req);
        var v2 = BuildV2("film1");
        var first = MovieComposerV3.Compose("film1", v2, req, plan, D, E, N);
        for (int i = 0; i < 3; i++)
        {
            var again = MovieComposerV3.Compose("film1", v2, req, plan, D, E, N);
            again.CompositionV3HashBlake2bHex.Should().Be(first.CompositionV3HashBlake2bHex);
            again.SignatureHex.Should().Be(first.SignatureHex);
        }
    }

    [Fact] public void Tamper_Detected_On_Counterfactual_Collision()
    {
        if (!Active) return;
        var req = MakeRequest();
        var plan = MakePlan(req);
        var v2 = BuildV2("film1");
        var v3 = MovieComposerV3.Compose("film1", v2, req, plan, D, E, N);
        var bad = v3 with { UpcCounterfactualHashHex = v3.UpcReasonTraceHashHex };
        MovieComposerV3.Verify(bad, E, N).Should().BeFalse();
    }
}
