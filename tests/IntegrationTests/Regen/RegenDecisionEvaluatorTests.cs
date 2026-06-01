// E8.R4 — Regen decision evaluator.

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Regen.V1.Chain;
using SharedLibrary.Intelligence.Regen.V1.Decide;
using SharedLibrary.Intelligence.Regen.V1.Policy;
using SharedLibrary.Intelligence.Regen.V1.Request;
using Xunit;

namespace IntegrationTests.Regen;

[Trait("Phase", "Real-Regen-R4")]
public sealed class RegenDecisionEvaluatorTests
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
    public void Allowed_Low_Score_Early_Attempt()
    {
        var chain = ChainOf(Req("r1", Genesis, 1, 100_000L));
        var r = RegenLoopEvaluator.Evaluate(Policy(), chain, D, E, N);
        r.Allowed.Should().BeTrue();
        r.ReasonCode.Should().Be("allowed");
        r.Schema.Should().Be(RegenDecisionReceipt.SchemaTag);
        RegenLoopEvaluator.Verify(r, E, N).Should().BeTrue();
    }

    [Fact]
    public void Denied_When_Attempts_Exhausted()
    {
        var r1 = Req("r1", Genesis, 1, 100_000L);
        var r2 = Req("r2", r1.RequestHashBlake2b, 2, 100_000L);
        var r3 = Req("r3", r2.RequestHashBlake2b, 3, 100_000L);
        var chain = ChainOf(r1, r2, r3);
        var d = RegenLoopEvaluator.Evaluate(Policy(), chain, D, E, N);
        d.Allowed.Should().BeFalse();
        d.ReasonCode.Should().Be("denied-attempts-exhausted");
    }

    [Fact]
    public void Denied_When_Score_Met()
    {
        var chain = ChainOf(Req("r1", Genesis, 1, Threshold));
        var d = RegenLoopEvaluator.Evaluate(Policy(), chain, D, E, N);
        d.Allowed.Should().BeFalse();
        d.ReasonCode.Should().Be("denied-score-met");
    }

    [Fact]
    public void Score_Met_Dominates_Exhausted()
    {
        var r1 = Req("r1", Genesis, 1, 100_000L);
        var r2 = Req("r2", r1.RequestHashBlake2b, 2, 100_000L);
        var r3 = Req("r3", r2.RequestHashBlake2b, 3, Threshold + 1);
        var chain = ChainOf(r1, r2, r3);
        var d = RegenLoopEvaluator.Evaluate(Policy(), chain, D, E, N);
        d.ReasonCode.Should().Be("denied-score-met");
    }

    [Fact]
    public void Receipt_Carries_Policy_And_Chain_Hashes()
    {
        var policy = Policy();
        var chain = ChainOf(Req("r1", Genesis, 1, 100_000L));
        var d = RegenLoopEvaluator.Evaluate(policy, chain, D, E, N);
        d.PolicyHashBlake2b.Should().Be(policy.PolicyHashBlake2b);
        d.ChainHashBlake2b.Should().Be(chain.ChainHashBlake2b);
    }

    [Fact]
    public void Refuses_Policy_Unsigned()
    {
        var bad = RegenPolicySigner.Assemble("p", 3, Threshold);
        var chain = ChainOf(Req("r1", Genesis, 1, 0));
        Action a = () => RegenLoopEvaluator.Evaluate(bad, chain, D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.reflect.regen.decide|policy-unsigned");
    }

    [Fact]
    public void Refuses_Chain_Unsigned()
    {
        var unsigned = RegenChainSigner.Assemble(ImmutableArray.Create(Req("r1", Genesis, 1, 0)), E, N);
        Action a = () => RegenLoopEvaluator.Evaluate(Policy(), unsigned, D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.reflect.regen.decide|chain-unsigned");
    }

    [Fact]
    public void Determinism_Repeated_Calls_Identical_Bytes()
    {
        var p = Policy();
        var c = ChainOf(Req("r1", Genesis, 1, 100_000L));
        var a = RegenLoopEvaluator.Evaluate(p, c, D, E, N);
        var b = RegenLoopEvaluator.Evaluate(p, c, D, E, N);
        a.ReceiptHashBlake2b.Should().Be(b.ReceiptHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }
}
