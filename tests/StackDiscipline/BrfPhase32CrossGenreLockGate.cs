// Bharat Cinema OS · BRF Phase 32 · Cross-Genre lock gate (universal).
// Env: RUN_BRF_PHASE32_CROSSGENRE_LOCK=1

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Brf.V1;
using SharedLibrary.Intelligence.GenrePolicy.V1;
using SharedLibrary.Intelligence.SymbolicVfx.V1;
using SharedLibrary.Intelligence.Taxonomy.V1;
using Xunit;

namespace StackDiscipline.BrfPhase32CrossGenreLockGate;

public sealed class BrfPhase32CrossGenreLockGate
{
    private const string Ns = "cinema.world.brf.crossgenre";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_BRF_PHASE32_CROSSGENRE_LOCK") == "1";

    private static MovieFrame MakeFrame(string id, LokaAnchorId anchor, GenreId genre, TerrainArchetypeId arch,
                                        double beautyValue, double intensity)
    {
        var beauty = BeautyFrameSigner.Mint(id, anchor, genre, new BeautyHarmonics(beautyValue, beautyValue, beautyValue, beautyValue), D, E, N);
        var thr    = MovieFixtureHelper.Thresholds(D, E, N);
        var act    = BrfActivationKernel.Step(anchor, genre, intensity, thr, MovieFixtureHelper.Hex64("og"), MovieFixtureHelper.Hex64("ag"), D, E, N);
        return new MovieFrame(id, anchor, genre, arch, beauty, act);
    }

    private static (List<MovieFrame> frames, List<BrfResonanceLink> links) BuildPassing() =>
        (MovieFixtureHelper.BuildPassingMovie(D, E, N).Item1,
         MovieFixtureHelper.BuildPassingMovie(D, E, N).Item2);

    // ---------- ungated structural pins ----------
    [Fact] public void Schema_Pinned()
    {
        CrossGenreVerdict.SchemaTag.Should().Be("cinema.world.brf.crossgenre.verdict.v1");
        CrossGenreVerdict.ArchetypeHardCeiling.Should().Be(24);
        CrossGenreVerdict.CrossGenreReuseTarget.Should().Be(0.60);
        CrossGenreVerdict.BeautyAverageTarget.Should().Be(0.65);
        CrossGenreVerdict.ResonanceDensityTarget.Should().Be(0.50);
    }

    [Fact] public void Namespace_Pinned() => CrossGenreEngine.Ns.Should().Be(Ns);

    // ---------- env-gated facts ----------
    [Fact] public void Fact01_Evaluate_PassingMovie_Verifies()
    {
        if (!Active) return;
        var (frames, links) = BuildPassing();
        var v = CrossGenreEngine.Evaluate("test-movie", frames, links, D, E, N);
        v.Schema.Should().Be("cinema.world.brf.crossgenre.verdict.v1");
        CrossGenreEngine.Verify(v, E, N).Should().BeTrue();
        v.MovieId.Should().Be("test-movie");
    }

    [Fact] public void Fact02_Determinism_RepeatedEvaluationIdentical()
    {
        if (!Active) return;
        var (frames, links) = BuildPassing();
        var a = CrossGenreEngine.Evaluate("m", frames, links, D, E, N);
        var b = CrossGenreEngine.Evaluate("m", frames, links, D, E, N);
        a.VerdictHashBlake2bHex.Should().Be(b.VerdictHashBlake2bHex);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact] public void Fact03_TamperedSignatureRejected()
    {
        if (!Active) return;
        var (frames, links) = BuildPassing();
        var v   = CrossGenreEngine.Evaluate("m", frames, links, D, E, N);
        var bad = v with { VerdictHashBlake2bHex = new string('0', 64) };
        CrossGenreEngine.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Fact04_EmptyFramesRejected()
    {
        if (!Active) return;
        Action act = () => CrossGenreEngine.Evaluate("m", Array.Empty<MovieFrame>(), Array.Empty<BrfResonanceLink>(), D, E, N);
        act.Should().Throw<InvalidOperationException>();
    }
}
