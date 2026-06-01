// E19.K5 — Casting proposal emission.

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cast.V1.Candidate;
using SharedLibrary.Intelligence.Cast.V1.Pool;
using SharedLibrary.Intelligence.Cast.V1.Proposal;
using SharedLibrary.Intelligence.Cast.V1.Query;
using Xunit;

namespace IntegrationTests.Cast;

[Trait("Phase", "Real-Cast-K5")]
public sealed class CastingProposerTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static CastingCandidate Cand(string id, string m, string v, string t) =>
        CastingCandidateSigner.Sign(CastingCandidateSigner.Assemble(id, m, v, t, 1_000_000L), D, E, N);

    private static CastingPool Pool() =>
        CastingPoolSigner.Sign(
            CastingPoolSigner.Assemble(ImmutableArray.Create(
                Cand("c-krishna", "morph.divine", "voice.tenor", "temp.serene"),    // 3
                Cand("c-bhima", "morph.divine", "voice.bass", "temp.serene"),       // 2
                Cand("c-akula", "morph.divine", "voice.tenor", "temp.fierce")       // 2
            ), E, N), D, E, N);

    private static CastingQuery Q() =>
        CastingQuerySigner.Sign(CastingQuerySigner.Assemble("q1", "morph.divine", "voice.tenor", "temp.serene"), D, E, N);

    [Fact]
    public void Proposals_Signed_And_Ordered()
    {
        var p = CastingProposer.Propose(Pool(), Q(), D, E, N);
        p.Length.Should().Be(3);
        p.Select(x => x.CandidateId).Should().Equal("c-krishna", "c-akula", "c-bhima");
        foreach (var x in p) CastingProposer.Verify(x, E, N).Should().BeTrue();
    }

    [Fact]
    public void Proposals_Carry_Schema_And_Pool_Hash()
    {
        var pool = Pool();
        var p = CastingProposer.Propose(pool, Q(), D, E, N);
        p[0].Schema.Should().Be(CastingProposal.SchemaTag);
        p[0].PoolHashBlake2b.Should().Be(pool.PoolHashBlake2b);
        p[0].QueryId.Should().Be("q1");
    }

    [Fact]
    public void Score_Persisted_Per_Proposal()
    {
        var p = CastingProposer.Propose(Pool(), Q(), D, E, N);
        p.First(x => x.CandidateId == "c-krishna").ScoreMicro.Should().Be(3_000_000L);
        p.First(x => x.CandidateId == "c-akula").ScoreMicro.Should().Be(2_000_000L);
    }

    [Fact]
    public void Counterfactual_Carries_Best_Alternative()
    {
        var p = CastingProposer.Propose(Pool(), Q(), D, E, N);
        // c-krishna's best alt = c-akula (tie 2_000_000 with c-bhima, ordinal asc)
        p.First(x => x.CandidateId == "c-krishna").CounterfactualReason
            .Should().Be("cinema.cast.proposal|cand:c-krishna|score:3000000|alt:c-akula");
    }

    [Fact]
    public void Counterfactual_None_When_Alone()
    {
        var lone = CastingPoolSigner.Sign(
            CastingPoolSigner.Assemble(ImmutableArray.Create(Cand("c-only", "morph.divine", "voice.tenor", "temp.serene")), E, N),
            D, E, N);
        var p = CastingProposer.Propose(lone, Q(), D, E, N);
        p[0].CounterfactualReason.Should().EndWith("|alt:none");
    }

    [Fact]
    public void NeverGatesDeterminism_True()
    {
        var p = CastingProposer.Propose(Pool(), Q(), D, E, N);
        p.Should().OnlyContain(x => x.NeverGatesDeterminism);
    }

    [Fact]
    public void Determinism_Repeated_Calls_Identical_Bytes()
    {
        var a = CastingProposer.Propose(Pool(), Q(), D, E, N);
        var b = CastingProposer.Propose(Pool(), Q(), D, E, N);
        a.Select(x => x.ProposalHashBlake2b).Should().Equal(b.Select(x => x.ProposalHashBlake2b));
        a.Select(x => x.SignatureHex).Should().Equal(b.Select(x => x.SignatureHex));
    }

    [Fact]
    public void Refuses_Pool_Unsigned()
    {
        var bad = CastingPoolSigner.Assemble(ImmutableArray.Create(Cand("c", "m", "v", "t")), E, N);
        Action a = () => CastingProposer.Propose(bad, Q(), D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cast.proposal|pool-unsigned");
    }

    [Fact]
    public void Refuses_Query_Unsigned()
    {
        var bad = CastingQuerySigner.Assemble("q", "m", "v", "t");
        Action a = () => CastingProposer.Propose(Pool(), bad, D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cast.proposal|query-unsigned");
    }

    [Fact]
    public void Empty_When_No_Match()
    {
        var q = CastingQuerySigner.Sign(CastingQuerySigner.Assemble("q", "morph.X", "voice.X", "temp.X"), D, E, N);
        var p = CastingProposer.Propose(Pool(), q, D, E, N);
        p.Should().BeEmpty();
    }
}
