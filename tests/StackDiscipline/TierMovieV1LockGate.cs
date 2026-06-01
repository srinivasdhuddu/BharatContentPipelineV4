// Bharat Cinema OS · Tier 7.1 · Movie V1 composition lock gate (universal).
// Env: RUN_TIER7_1_MOVIE_LOCK=1

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Movie.V1;
using Xunit;

namespace StackDiscipline.TierMovieV1LockGate;

public sealed class TierMovieV1LockGate
{
    private const string Ns = "cinema.movie.composition";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER7_1_MOVIE_LOCK") == "1";

    [Fact] public void Schema_Pinned()
    {
        MovieComposition.SchemaTag.Should().Be("cinema.movie.composition.v1");
        MovieComposition.MinReasonTraceCount.Should().Be(6);
        MovieComposition.MinBeatCount.Should().Be(1);
        MovieComposition.HashHexBytes.Should().Be(64);
    }

    [Fact] public void Namespace_Pinned()
    {
        MovieComposer.Ns.Should().Be(Ns);
        MovieComposer.Reason("x").Should().Be(Ns + "/x");
    }

    [Fact] public void Fact01_BuildAndVerify()
    {
        if (!Active) return;
        var v1 = MovieFixtureHelper.BuildV1("test-movie", D, E, N);
        v1.Schema.Should().Be("cinema.movie.composition.v1");
        v1.MovieId.Should().Be("test-movie");
        MovieComposer.Verify(v1, E, N).Should().BeTrue();
        v1.ReasonTrace.Should().HaveCountGreaterThanOrEqualTo(MovieComposition.MinReasonTraceCount);
        v1.BeatCount.Should().BeGreaterThanOrEqualTo(MovieComposition.MinBeatCount);
        v1.CompositionHashBlake2bHex.Length.Should().Be(64);
    }

    [Fact] public void Fact02_Determinism()
    {
        if (!Active) return;
        var a = MovieFixtureHelper.BuildV1("m", D, E, N);
        var b = MovieFixtureHelper.BuildV1("m", D, E, N);
        a.CompositionHashBlake2bHex.Should().Be(b.CompositionHashBlake2bHex);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact] public void Fact03_TamperRejected()
    {
        if (!Active) return;
        var v1 = MovieFixtureHelper.BuildV1("m", D, E, N);
        var bad = v1 with { CompositionHashBlake2bHex = new string('0', 64) };
        MovieComposer.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Fact04_AnyMovieIdAccepted()
    {
        if (!Active) return;
        var a = MovieFixtureHelper.BuildV1("ramayana-ep1", D, E, N);
        var b = MovieFixtureHelper.BuildV1("mahabharata-ep17", D, E, N);
        a.MovieId.Should().Be("ramayana-ep1");
        b.MovieId.Should().Be("mahabharata-ep17");
        MovieComposer.Verify(a, E, N).Should().BeTrue();
        MovieComposer.Verify(b, E, N).Should().BeTrue();
        a.CompositionHashBlake2bHex.Should().NotBe(b.CompositionHashBlake2bHex);
    }
}
