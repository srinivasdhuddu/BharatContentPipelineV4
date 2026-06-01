// E8.R6 — Regen loop reseal end-to-end.

using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Regen.V1.Chain;
using SharedLibrary.Intelligence.Regen.V1.Decide;
using SharedLibrary.Intelligence.Regen.V1.Policy;
using SharedLibrary.Intelligence.Regen.V1.Proposal;
using SharedLibrary.Intelligence.Regen.V1.Request;
using Xunit;

namespace IntegrationTests.Regen;

[Trait("Phase", "Real-Regen-R6")]
public sealed class RegenLoopResealTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string Axis = "axis.story";
    private const string Genesis = "0000000000000000000000000000000000000000000000000000000000000000";
    private const long Threshold = 500_000L;

    private static RegenPolicy SignedPolicy() =>
        RegenPolicySigner.Sign(RegenPolicySigner.Assemble("policy-default", 3, Threshold), D, E, N);

    private static RegenRequest Req(string id, string prev, int attempt, long score) =>
        RegenRequestSigner.Sign(RegenRequestSigner.Assemble(id, Axis, prev, attempt, score, Threshold), D, E, N);

    private static RegenChain Chain(params RegenRequest[] rs) =>
        RegenChainSigner.Sign(RegenChainSigner.Assemble(rs.ToImmutableArray(), E, N), D, E, N);

    [Fact]
    public void Positive_Fixture_Allowed_FullChain_Verifies()
    {
        var policy = SignedPolicy();
        var chain = Chain(Req("r1", Genesis, 1, 100_000L));
        RegenPolicySigner.Verify(policy, E, N).Should().BeTrue();
        RegenChainSigner.Verify(chain, E, N).Should().BeTrue();

        var receipt = RegenLoopEvaluator.Evaluate(policy, chain, D, E, N);
        receipt.Allowed.Should().BeTrue();
        receipt.ReasonCode.Should().Be("allowed");
        RegenLoopEvaluator.Verify(receipt, E, N).Should().BeTrue();

        var proposal = RegenProposer.Propose(policy, chain, D, E, N);
        proposal.Allowed.Should().BeTrue();
        proposal.NeverGatesDeterminism.Should().BeTrue();
        RegenProposer.Verify(proposal, E, N).Should().BeTrue();
    }

    [Fact]
    public void Exhausted_Fixture_Denied_FullChain_Verifies()
    {
        var policy = SignedPolicy();
        var r1 = Req("r1", Genesis, 1, 100_000L);
        var r2 = Req("r2", r1.RequestHashBlake2b, 2, 100_000L);
        var r3 = Req("r3", r2.RequestHashBlake2b, 3, 100_000L);
        var chain = Chain(r1, r2, r3);

        var receipt = RegenLoopEvaluator.Evaluate(policy, chain, D, E, N);
        receipt.Allowed.Should().BeFalse();
        receipt.ReasonCode.Should().Be("denied-attempts-exhausted");

        var proposal = RegenProposer.Propose(policy, chain, D, E, N);
        proposal.AttemptCount.Should().Be(3);
        proposal.CounterfactualReason.Should().Contain("denied-attempts-exhausted");
        RegenProposer.Verify(proposal, E, N).Should().BeTrue();
    }

    [Fact]
    public void ScoreMet_Fixture_Denied_FullChain_Verifies()
    {
        var policy = SignedPolicy();
        var r1 = Req("r1", Genesis, 1, 100_000L);
        var r2 = Req("r2", r1.RequestHashBlake2b, 2, 600_000L);
        var chain = Chain(r1, r2);

        var receipt = RegenLoopEvaluator.Evaluate(policy, chain, D, E, N);
        receipt.ReasonCode.Should().Be("denied-score-met");

        var proposal = RegenProposer.Propose(policy, chain, D, E, N);
        proposal.Allowed.Should().BeFalse();
        proposal.CounterfactualReason.Should()
            .Be("cinema.reflect.regen.proposal|allowed:false|reason:denied-score-met|attempts:2");
        RegenProposer.Verify(proposal, E, N).Should().BeTrue();
    }

    [Fact]
    public void Cil1_Proposal_Never_Gates_Determinism()
    {
        var policy = SignedPolicy();
        var chain = Chain(Req("r1", Genesis, 1, 100_000L));
        var proposal = RegenProposer.Propose(policy, chain, D, E, N);
        proposal.NeverGatesDeterminism.Should().BeTrue();
    }

    [Fact]
    public void Cil3_Counterfactual_On_Every_Output_Format()
    {
        var policy = SignedPolicy();
        var chain = Chain(Req("r1", Genesis, 1, 100_000L));
        var proposal = RegenProposer.Propose(policy, chain, D, E, N);
        proposal.CounterfactualReason.Should().StartWith("cinema.reflect.regen.proposal|");
        proposal.CounterfactualReason.Should().Contain("|allowed:");
        proposal.CounterfactualReason.Should().Contain("|reason:");
        proposal.CounterfactualReason.Should().Contain("|attempts:");
    }

    [Fact]
    public void Determinism_Same_Inputs_Yield_Identical_Receipt_And_Proposal()
    {
        var policy = SignedPolicy();
        var chain = Chain(Req("r1", Genesis, 1, 100_000L));
        var p1 = RegenProposer.Propose(policy, chain, D, E, N);
        var p2 = RegenProposer.Propose(policy, chain, D, E, N);
        p1.ProposalHashBlake2b.Should().Be(p2.ProposalHashBlake2b);
        p1.SignatureHex.Should().Be(p2.SignatureHex);
        p1.ReceiptHashBlake2b.Should().Be(p2.ReceiptHashBlake2b);
    }
}
