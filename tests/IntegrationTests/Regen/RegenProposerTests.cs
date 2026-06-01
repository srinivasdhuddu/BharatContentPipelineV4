// E8.R5 — Regen proposal emission.

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Regen.V1.Chain;
using SharedLibrary.Intelligence.Regen.V1.Policy;
using SharedLibrary.Intelligence.Regen.V1.Proposal;
using SharedLibrary.Intelligence.Regen.V1.Request;
using Xunit;

namespace IntegrationTests.Regen;

[Trait("Phase", "Real-Regen-R5")]
public sealed class RegenProposerTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string Axis = "axis.story";
    private const string Genesis = "0000000000000000000000000000000000000000000000000000000000000000";
    private const long Threshold = 500_000L;

    private static RegenPolicy Policy() =>
        RegenPolicySigner.Sign(RegenPolicySigner.Assemble("policy-default", 3, Threshold), D, E, N);

    private static RegenRequest Req(string id, string prev, int attempt, long score) =>
        RegenRequestSigner.Sign(RegenRequestSigner.Assemble(id, Axis, prev, attempt, score, Threshold), D, E, N);

    private static RegenChain ChainOf(params RegenRequest[] rs) =>
        RegenChainSigner.Sign(RegenChainSigner.Assemble(rs.ToImmutableArray(), E, N), D, E, N);

    [Fact]
    public void Proposal_Allowed_Signed()
    {
        var p = RegenProposer.Propose(Policy(), ChainOf(Req("r1", Genesis, 1, 100_000L)), D, E, N);
        p.Allowed.Should().BeTrue();
        p.ReasonCode.Should().Be("allowed");
        p.AttemptCount.Should().Be(1);
        p.NeverGatesDeterminism.Should().BeTrue();
        p.Schema.Should().Be(RegenProposal.SchemaTag);
        RegenProposer.Verify(p, E, N).Should().BeTrue();
    }

    [Fact]
    public void Proposal_Denied_Exhausted()
    {
        var r1 = Req("r1", Genesis, 1, 100_000L);
        var r2 = Req("r2", r1.RequestHashBlake2b, 2, 100_000L);
        var r3 = Req("r3", r2.RequestHashBlake2b, 3, 100_000L);
        var p = RegenProposer.Propose(Policy(), ChainOf(r1, r2, r3), D, E, N);
        p.Allowed.Should().BeFalse();
        p.ReasonCode.Should().Be("denied-attempts-exhausted");
        p.AttemptCount.Should().Be(3);
    }

    [Fact]
    public void Proposal_Denied_Score_Met()
    {
        var p = RegenProposer.Propose(Policy(), ChainOf(Req("r1", Genesis, 1, Threshold)), D, E, N);
        p.Allowed.Should().BeFalse();
        p.ReasonCode.Should().Be("denied-score-met");
    }

    [Fact]
    public void Counterfactual_Format()
    {
        var p = RegenProposer.Propose(Policy(), ChainOf(Req("r1", Genesis, 1, 100_000L)), D, E, N);
        p.CounterfactualReason.Should()
            .Be("cinema.reflect.regen.proposal|allowed:true|reason:allowed|attempts:1");
    }

    [Fact]
    public void Counterfactual_Denied_False()
    {
        var p = RegenProposer.Propose(Policy(), ChainOf(Req("r1", Genesis, 1, Threshold)), D, E, N);
        p.CounterfactualReason.Should().StartWith("cinema.reflect.regen.proposal|allowed:false");
    }

    [Fact]
    public void Determinism_Repeated_Calls_Identical_Bytes()
    {
        var p1 = RegenProposer.Propose(Policy(), ChainOf(Req("r1", Genesis, 1, 100_000L)), D, E, N);
        var p2 = RegenProposer.Propose(Policy(), ChainOf(Req("r1", Genesis, 1, 100_000L)), D, E, N);
        p1.ProposalHashBlake2b.Should().Be(p2.ProposalHashBlake2b);
        p1.SignatureHex.Should().Be(p2.SignatureHex);
    }

    [Fact]
    public void Refuses_Policy_Unsigned()
    {
        var bad = RegenPolicySigner.Assemble("p", 3, Threshold);
        Action a = () => RegenProposer.Propose(bad, ChainOf(Req("r1", Genesis, 1, 0)), D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.reflect.regen.proposal|policy-unsigned");
    }

    [Fact]
    public void Refuses_Chain_Unsigned()
    {
        var unsigned = RegenChainSigner.Assemble(ImmutableArray.Create(Req("r1", Genesis, 1, 0)), E, N);
        Action a = () => RegenProposer.Propose(Policy(), unsigned, D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.reflect.regen.proposal|chain-unsigned");
    }
}
