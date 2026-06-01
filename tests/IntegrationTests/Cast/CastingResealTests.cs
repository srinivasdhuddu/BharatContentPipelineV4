// E19.K6 — Casting reseal end-to-end.

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cast.V1.Candidate;
using SharedLibrary.Intelligence.Cast.V1.Matcher;
using SharedLibrary.Intelligence.Cast.V1.Pool;
using SharedLibrary.Intelligence.Cast.V1.Proposal;
using SharedLibrary.Intelligence.Cast.V1.Query;
using Xunit;

namespace IntegrationTests.Cast;

[Trait("Phase", "Real-Cast-K6")]
public sealed class CastingResealTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static CastingCandidate Cand(string id, string m, string v, string t, long avail = 1_000_000L) =>
        CastingCandidateSigner.Sign(CastingCandidateSigner.Assemble(id, m, v, t, avail), D, E, N);

    private static CastingPool Pool() =>
        CastingPoolSigner.Sign(
            CastingPoolSigner.Assemble(ImmutableArray.Create(
                Cand("c-arjuna",   "morph.warrior", "voice.bass",  "temp.fierce"),
                Cand("c-bhima",    "morph.divine",  "voice.bass",  "temp.serene"),
                Cand("c-draupadi", "morph.divine",  "voice.alto",  "temp.serene"),
                Cand("c-krishna",  "morph.divine",  "voice.tenor", "temp.serene"),
                Cand("c-yudhi",    "morph.divine",  "voice.tenor", "temp.fierce")
            ), E, N), D, E, N);

    private static CastingQuery Q(string id, string m, string v, string t) =>
        CastingQuerySigner.Sign(CastingQuerySigner.Assemble(id, m, v, t), D, E, N);

    [Fact]
    public void Full_Pipeline_Pool_To_Proposals()
    {
        var pool = Pool();
        var q = Q("q-hero", "morph.divine", "voice.tenor", "temp.serene");
        var matches = CastingMatcher.Match(pool, q, E, N);
        var proposals = CastingProposer.Propose(pool, q, D, E, N);
        proposals.Length.Should().Be(matches.Length);
        proposals.Select(p => p.CandidateId).Should().Equal(matches.Select(c => c.CandidateId));
    }

    [Fact]
    public void Top_Pick_Is_Krishna_For_Hero_Query()
    {
        var p = CastingProposer.Propose(Pool(), Q("q", "morph.divine", "voice.tenor", "temp.serene"), D, E, N);
        p[0].CandidateId.Should().Be("c-krishna");
        p[0].ScoreMicro.Should().Be(3_000_000L);
    }

    [Fact]
    public void All_Proposals_Sign_Verify()
    {
        var p = CastingProposer.Propose(Pool(), Q("q", "morph.divine", "voice.tenor", "temp.serene"), D, E, N);
        p.Should().NotBeEmpty();
        foreach (var x in p) CastingProposer.Verify(x, E, N).Should().BeTrue();
    }

    [Fact]
    public void Determinism_Repeat_Identical_Bytes()
    {
        var pool = Pool();
        var q = Q("q-hero", "morph.divine", "voice.tenor", "temp.serene");
        var a = CastingProposer.Propose(pool, q, D, E, N);
        var b = CastingProposer.Propose(pool, q, D, E, N);
        a.Select(x => x.ProposalHashBlake2b).Should().Equal(b.Select(x => x.ProposalHashBlake2b));
        a.Select(x => x.SignatureHex).Should().Equal(b.Select(x => x.SignatureHex));
    }

    [Fact]
    public void Cil_NeverGatesDeterminism_Honoured()
    {
        var p = CastingProposer.Propose(Pool(), Q("q", "morph.divine", "voice.tenor", "temp.serene"), D, E, N);
        p.Should().OnlyContain(x => x.NeverGatesDeterminism);
    }

    [Fact]
    public void Cil_Counterfactual_On_Every_Proposal()
    {
        var p = CastingProposer.Propose(Pool(), Q("q", "morph.divine", "voice.tenor", "temp.serene"), D, E, N);
        p.Should().OnlyContain(x => x.CounterfactualReason.StartsWith("cinema.cast.proposal|cand:", StringComparison.Ordinal));
    }

    [Fact]
    public void Pool_Hash_Bound_To_Every_Proposal()
    {
        var pool = Pool();
        var p = CastingProposer.Propose(pool, Q("q", "morph.divine", "voice.tenor", "temp.serene"), D, E, N);
        p.Should().OnlyContain(x => x.PoolHashBlake2b == pool.PoolHashBlake2b);
    }

    [Fact]
    public void Different_Query_Yields_Different_Top_Pick()
    {
        var heroProposals = CastingProposer.Propose(Pool(), Q("q1", "morph.divine", "voice.tenor", "temp.serene"), D, E, N);
        var warriorProposals = CastingProposer.Propose(Pool(), Q("q2", "morph.warrior", "voice.bass", "temp.fierce"), D, E, N);
        heroProposals[0].CandidateId.Should().Be("c-krishna");
        warriorProposals[0].CandidateId.Should().Be("c-arjuna");
    }

    [Fact]
    public void Schema_Tags_Consistent()
    {
        var pool = Pool();
        var p = CastingProposer.Propose(pool, Q("q", "morph.divine", "voice.tenor", "temp.serene"), D, E, N);
        pool.Schema.Should().Be(CastingPool.SchemaTag);
        pool.Candidates[0].Schema.Should().Be(CastingCandidate.SchemaTag);
        p[0].Schema.Should().Be(CastingProposal.SchemaTag);
    }
}
