// E19.K4 — Casting matcher.

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cast.V1.Candidate;
using SharedLibrary.Intelligence.Cast.V1.Matcher;
using SharedLibrary.Intelligence.Cast.V1.Pool;
using SharedLibrary.Intelligence.Cast.V1.Query;
using Xunit;

namespace IntegrationTests.Cast;

[Trait("Phase", "Real-Cast-K4")]
public sealed class CastingMatcherTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static CastingCandidate Cand(string id, string m, string v, string t) =>
        CastingCandidateSigner.Sign(CastingCandidateSigner.Assemble(id, m, v, t, 1_000_000L), D, E, N);

    private static CastingPool Pool() =>
        CastingPoolSigner.Sign(
            CastingPoolSigner.Assemble(ImmutableArray.Create(
                Cand("c-krishna", "morph.divine", "voice.tenor", "temp.serene"),    // 3 matches
                Cand("c-arjuna", "morph.warrior", "voice.bass", "temp.fierce"),     // 0 matches
                Cand("c-bhima", "morph.divine", "voice.bass", "temp.serene"),       // 2 matches
                Cand("c-akula", "morph.divine", "voice.tenor", "temp.fierce")       // 2 matches
            ), E, N),
            D, E, N);

    private static CastingQuery Q() =>
        CastingQuerySigner.Sign(CastingQuerySigner.Assemble("q1", "morph.divine", "voice.tenor", "temp.serene"), D, E, N);

    [Fact]
    public void Match_Returns_Ordered_By_Score_Desc_Then_Id_Asc()
    {
        var r = CastingMatcher.Match(Pool(), Q(), E, N);
        r.Select(c => c.CandidateId).Should().Equal("c-krishna", "c-akula", "c-bhima");
    }

    [Fact]
    public void Excludes_Zero_Score()
    {
        var r = CastingMatcher.Match(Pool(), Q(), E, N);
        r.Select(c => c.CandidateId).Should().NotContain("c-arjuna");
    }

    [Fact]
    public void Score_Sum_Of_Axes()
    {
        var c = Cand("x", "morph.divine", "voice.tenor", "temp.serene");
        var q = CastingQuerySigner.Assemble("q", "morph.divine", "voice.tenor", "temp.serene");
        CastingMatcher.ScoreMicro(c, q).Should().Be(3_000_000L);
    }

    [Fact]
    public void Score_Zero_No_Match()
    {
        var c = Cand("x", "a", "b", "c");
        var q = CastingQuerySigner.Assemble("q", "x", "y", "z");
        CastingMatcher.ScoreMicro(c, q).Should().Be(0L);
    }

    [Fact]
    public void Determinism_Repeated_Calls_Identical()
    {
        var r1 = CastingMatcher.Match(Pool(), Q(), E, N);
        var r2 = CastingMatcher.Match(Pool(), Q(), E, N);
        r1.Should().Equal(r2);
    }

    [Fact]
    public void Refuses_Pool_Unsigned()
    {
        var bad = CastingPoolSigner.Assemble(ImmutableArray.Create(Cand("c", "m", "v", "t")), E, N); // unsigned
        Action a = () => CastingMatcher.Match(bad, Q(), E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cast.matcher|pool-unsigned");
    }

    [Fact]
    public void Refuses_Query_Unsigned()
    {
        var bad = CastingQuerySigner.Assemble("q", "m", "v", "t");
        Action a = () => CastingMatcher.Match(Pool(), bad, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cast.matcher|query-unsigned");
    }

    [Fact]
    public void Empty_Result_When_No_Match()
    {
        var q = CastingQuerySigner.Sign(CastingQuerySigner.Assemble("q", "morph.X", "voice.X", "temp.X"), D, E, N);
        var r = CastingMatcher.Match(Pool(), q, E, N);
        r.Should().BeEmpty();
    }
}
