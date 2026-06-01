// Bharat Cinema OS · Tier 7.2 · Movie V2 composition lock gate (universal).
// Env: RUN_TIER7_2_MOVIE_V2_LOCK=1

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Movie.V2;
using Xunit;

namespace StackDiscipline.TierMovieV2LockGate;

public sealed class TierMovieV2LockGate
{
    private const string Ns = "cinema.movie.composition.v2";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER7_2_MOVIE_V2_LOCK") == "1";

    [Fact] public void Schema_Pinned()
    {
        MovieCompositionV2.SchemaTag.Should().Be("cinema.movie.composition.v2");
        MovieCompositionV2.MinReasonTraceCount.Should().Be(6);
        MovieCompositionV2.HashHexBytes.Should().Be(64);
    }

    [Fact] public void Namespace_Pinned()
    {
        MovieComposerV2.Ns.Should().Be(Ns);
        MovieComposerV2.Reason("x").Should().Be(Ns + "/x");
    }

    [Fact] public void Fact01_BuildAndVerify()
    {
        if (!Active) return;
        var v2 = MovieFixtureHelper.BuildV2("test-movie", D, E, N);
        v2.Schema.Should().Be("cinema.movie.composition.v2");
        v2.MovieId.Should().Be("test-movie");
        MovieComposerV2.Verify(v2, E, N).Should().BeTrue();
        v2.ReasonTrace.Should().HaveCountGreaterThanOrEqualTo(MovieCompositionV2.MinReasonTraceCount);
        v2.CompositionV2HashBlake2bHex.Length.Should().Be(64);
        v2.V1CompositionHashHex.Length.Should().Be(64);
        v2.CmsRigCurveHashes.Count.Should().BeGreaterThan(0);
        v2.MeiEnvironmentHashes.Count.Should().BeGreaterThan(0);
        v2.ErmRenderHashes.Count.Should().BeGreaterThan(0);
        v2.SmlPoseProjectionHashes.Count.Should().BeGreaterThan(0);
    }

    [Fact] public void Fact02_Determinism()
    {
        if (!Active) return;
        var a = MovieFixtureHelper.BuildV2("m", D, E, N);
        var b = MovieFixtureHelper.BuildV2("m", D, E, N);
        a.CompositionV2HashBlake2bHex.Should().Be(b.CompositionV2HashBlake2bHex);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact] public void Fact03_TamperRejected()
    {
        if (!Active) return;
        var v2 = MovieFixtureHelper.BuildV2("m", D, E, N);
        var bad = v2 with { CompositionV2HashBlake2bHex = new string('0', 64) };
        MovieComposerV2.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Fact04_HashesCanonicallySorted()
    {
        if (!Active) return;
        var v2 = MovieFixtureHelper.BuildV2("m", D, E, N);
        v2.CmsRigCurveHashes      .Should().BeInAscendingOrder(StringComparer.Ordinal);
        v2.MeiEnvironmentHashes   .Should().BeInAscendingOrder(StringComparer.Ordinal);
        v2.ErmRenderHashes        .Should().BeInAscendingOrder(StringComparer.Ordinal);
        v2.SmlPoseProjectionHashes.Should().BeInAscendingOrder(StringComparer.Ordinal);
    }

    [Fact] public void Fact05_AnyMovieIdAccepted()
    {
        if (!Active) return;
        var a = MovieFixtureHelper.BuildV2("ramayana-ep1", D, E, N);
        var b = MovieFixtureHelper.BuildV2("mahabharata-ep17", D, E, N);
        a.MovieId.Should().Be("ramayana-ep1");
        b.MovieId.Should().Be("mahabharata-ep17");
        MovieComposerV2.Verify(a, E, N).Should().BeTrue();
        MovieComposerV2.Verify(b, E, N).Should().BeTrue();
    }
}
