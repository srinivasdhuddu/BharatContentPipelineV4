// Bharat Cinema OS · Tier 8.1 · ACPBR (E50) Audience Consciousness lock gate.
// Env: RUN_TIER8_1_ACPBR_LOCK=1
// Retires substitution debt D12 (architectural contract; learned model swaps in
// behind the same signed receipt shape per Vow-8).

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Acpbr.V1;
using Xunit;

namespace StackDiscipline.Tier81AcpbrLockGate;

public sealed class Tier81AcpbrLockGate
{
    private const string Ns = "cinema.acpbr.consciousness";
    private static readonly BigInteger D = 2753, E = 17, N = 3233;
    private static bool Active => Environment.GetEnvironmentVariable("RUN_TIER8_1_ACPBR_LOCK") == "1";

    // ---------- ungated structural pins ----------
    [Fact] public void Schema_Pinned()
    {
        AcpbrAudienceConsciousnessTensor.SchemaTag.Should().Be("cinema.acpbr.consciousness.v1");
        AcpbrAudienceConsciousnessTensor.ChannelCount.Should().Be(8);
        AcpbrAudienceConsciousnessTensor.HashHexBytes.Should().Be(64);
        AcpbrAudienceConsciousnessTensor.MinReasonTraceCount.Should().Be(4);
    }

    [Fact] public void Channels_Canonical_Order()
    {
        AcpbrAudienceConsciousnessTensor.CanonicalChannelNames.Should().BeEquivalentTo(new[]
        {
            "attention", "awe", "catharsis", "empathy",
            "fear",      "joy", "suspense",  "surrender",
        }, opts => opts.WithStrictOrdering());
    }

    [Fact] public void Namespace_Pinned()
    {
        AcpbrConsciousnessProjector.Ns.Should().Be(Ns);
        AcpbrConsciousnessProjector.Reason("x").Should().Be(Ns + "/x");
    }

    // ---------- env-gated facts ----------
    [Fact] public void Fact01_ProjectAndVerify()
    {
        if (!Active) return;
        var movie = MovieFixtureHelper.BuildV1("test-movie", D, E, N);
        var t = AcpbrConsciousnessProjector.Project(movie, beatId: 0, D, E, N);
        t.Schema.Should().Be("cinema.acpbr.consciousness.v1");
        t.MovieId.Should().Be("test-movie");
        t.BeatId.Should().Be(0);
        t.Channels.Count.Should().Be(8);
        t.Channels.Should().OnlyContain(c => c.Value >= 0.0 && c.Value <= 1.0);
        t.SourceMovieHashHex.Should().Be(movie.CompositionHashBlake2bHex);
        t.TensorHashBlake2bHex.Length.Should().Be(64);
        AcpbrConsciousnessProjector.Verify(t, E, N).Should().BeTrue();
    }

    [Fact] public void Fact02_Dominant_Is_Argmax()
    {
        if (!Active) return;
        var movie = MovieFixtureHelper.BuildV1("m", D, E, N);
        var t = AcpbrConsciousnessProjector.Project(movie, 0, D, E, N);
        var argmax = t.Channels.OrderByDescending(c => c.Value)
                               .ThenBy(c => c.Name, StringComparer.Ordinal).First();
        t.DominantChannelName.Should().Be(argmax.Name);
        t.DominantChannelValue.Should().Be(argmax.Value);
    }

    [Fact] public void Fact03_Determinism_Replay()
    {
        if (!Active) return;
        var movie = MovieFixtureHelper.BuildV1("m", D, E, N);
        var a = AcpbrConsciousnessProjector.Project(movie, 1, D, E, N);
        var b = AcpbrConsciousnessProjector.Project(movie, 1, D, E, N);
        a.TensorHashBlake2bHex.Should().Be(b.TensorHashBlake2bHex);
        a.SignatureHex.Should().Be(b.SignatureHex);
        for (int i = 0; i < 8; i++) a.Channels[i].Value.Should().Be(b.Channels[i].Value);
    }

    [Fact] public void Fact04_DifferentBeat_DifferentTensor()
    {
        if (!Active) return;
        var movie = MovieFixtureHelper.BuildV1("m", D, E, N);
        var a = AcpbrConsciousnessProjector.Project(movie, 0, D, E, N);
        var b = AcpbrConsciousnessProjector.Project(movie, 1, D, E, N);
        a.TensorHashBlake2bHex.Should().NotBe(b.TensorHashBlake2bHex);
    }

    [Fact] public void Fact05_DifferentMovie_DifferentTensor()
    {
        if (!Active) return;
        var m1 = MovieFixtureHelper.BuildV1("m1", D, E, N);
        var m2 = MovieFixtureHelper.BuildV1("m2", D, E, N);
        var t1 = AcpbrConsciousnessProjector.Project(m1, 0, D, E, N);
        var t2 = AcpbrConsciousnessProjector.Project(m2, 0, D, E, N);
        t1.TensorHashBlake2bHex.Should().NotBe(t2.TensorHashBlake2bHex);
        t1.SourceMovieHashHex.Should().NotBe(t2.SourceMovieHashHex);
    }

    [Fact] public void Fact06_TamperedTensorRejected()
    {
        if (!Active) return;
        var movie = MovieFixtureHelper.BuildV1("m", D, E, N);
        var t = AcpbrConsciousnessProjector.Project(movie, 0, D, E, N);
        var bad = t with { TensorHashBlake2bHex = new string('0', 64) };
        AcpbrConsciousnessProjector.Verify(bad, E, N).Should().BeFalse();
    }

    [Fact] public void Fact07_TamperedDominantRejected()
    {
        if (!Active) return;
        var movie = MovieFixtureHelper.BuildV1("m", D, E, N);
        var t = AcpbrConsciousnessProjector.Project(movie, 0, D, E, N);
        var swapped = t with { DominantChannelName = "fear" };
        if (string.Equals(t.DominantChannelName, "fear", StringComparison.Ordinal))
            swapped = t with { DominantChannelName = "joy" };
        AcpbrConsciousnessProjector.Verify(swapped, E, N).Should().BeFalse();
    }

    [Fact] public void Fact08_OutOfRangeBeatRejected()
    {
        if (!Active) return;
        var movie = MovieFixtureHelper.BuildV1("m", D, E, N);
        Action act = () => AcpbrConsciousnessProjector.Project(movie, movie.BeatCount + 5, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*beat-id-out-of-range*");
    }

    [Fact] public void Fact09_NegativeBeatRejected()
    {
        if (!Active) return;
        var movie = MovieFixtureHelper.BuildV1("m", D, E, N);
        Action act = () => AcpbrConsciousnessProjector.Project(movie, -1, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*beat-id-negative*");
    }

    [Fact] public void Fact10_UnverifiedMovieRejected()
    {
        if (!Active) return;
        var movie = MovieFixtureHelper.BuildV1("m", D, E, N);
        var bad = movie with { CompositionHashBlake2bHex = new string('0', 64) };
        Action act = () => AcpbrConsciousnessProjector.Project(bad, 0, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*movie-unverified*");
    }

    [Fact] public void Fact11_ReasonTrace_NamespaceEcho()
    {
        if (!Active) return;
        var movie = MovieFixtureHelper.BuildV1("m", D, E, N);
        var t = AcpbrConsciousnessProjector.Project(movie, 0, D, E, N);
        t.ReasonTrace.Should().HaveCountGreaterThanOrEqualTo(4);
        t.ReasonTrace.Should().OnlyContain(r => r.StartsWith(Ns + "/"));
    }

    [Fact] public void Fact12_AllBeats_VerifyAcrossMovie()
    {
        if (!Active) return;
        var movie = MovieFixtureHelper.BuildV1("m", D, E, N);
        for (long b = 0; b < movie.BeatCount; b++)
        {
            var t = AcpbrConsciousnessProjector.Project(movie, b, D, E, N);
            AcpbrConsciousnessProjector.Verify(t, E, N).Should().BeTrue($"beat {b} must verify");
            t.BeatId.Should().Be(b);
        }
    }
}
