// E15.T5 — Proposal-only gate (KAN-272). CIL #1.

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Taste.V1.Evaluator;
using SharedLibrary.Intelligence.Taste.V1.Gate;
using SharedLibrary.Intelligence.Taste.V1.Input;
using SharedLibrary.Intelligence.Taste.V1.Weights;
using Xunit;

namespace IntegrationTests.Taste;

[Trait("Phase", "Real-Taste-T5")]
public sealed class TasteGateTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TasteEvaluation Eval()
    {
        var w = TasteWeightVectorSigner.Sign(TasteWeightVectorSigner.Assemble("v1",
            ImmutableArray.Create(new TasteAxisWeight("a", 600_000L), new TasteAxisWeight("b", 400_000L))), D, E, N);
        var i = TasteScoreInputSigner.Sign(TasteScoreInputSigner.Assemble("r1",
            ImmutableArray.Create(new AxisScore("a", 700_000L), new AxisScore("b", 300_000L))), D, E, N);
        return TasteEvaluator.Evaluate(w, i, D, E, N);
    }

    [Fact]
    public void Proposal_Verifies_And_Binds_To_Eval()
    {
        var p = TasteGate.Propose(Eval(), "shot-pick", D, E, N);
        TasteGate.Verify(p, E, N).Should().BeTrue();
        p.Schema.Should().Be(TasteProposal.SchemaTag);
        p.EvaluationHashBlake2b.Should().Be(Eval().EvaluationHashBlake2b);
        p.ProposalKind.Should().Be("shot-pick");
        p.NeverGatesDeterminism.Should().BeTrue();
    }

    [Fact]
    public void Proposal_Reward_Mirrors_Eval()
    {
        var e = Eval();
        var p = TasteGate.Propose(e, "lens-hint", D, E, N);
        p.RewardMicro.Should().Be(e.RewardMicro);
    }

    [Fact]
    public void Refuses_Evaluation_Unsigned()
    {
        var e = Eval() with { SignatureHex = "" };
        Action a = () => TasteGate.Propose(e, "k", D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.taste.gate|evaluation-unsigned");
    }

    [Fact]
    public void Refuses_Proposal_Kind_Empty()
    {
        Action a = () => TasteGate.Propose(Eval(), "", D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.taste.gate|proposal-kind-empty");
    }

    [Fact]
    public void Refuses_Tampered_Reward()
    {
        var e = Eval();
        var tampered = e with { RewardMicro = e.RewardMicro + 1 };
        Action a = () => TasteGate.Propose(tampered, "k", D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.taste.gate|evaluation-unsigned");
    }

    [Fact]
    public void Tamper_Proposal_Breaks_Verify()
    {
        var p = TasteGate.Propose(Eval(), "k", D, E, N);
        TasteGate.Verify(p with { RewardMicro = p.RewardMicro + 1 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Determinism_Two_Proposals_Same_Hash()
    {
        var p1 = TasteGate.Propose(Eval(), "k", D, E, N);
        var p2 = TasteGate.Propose(Eval(), "k", D, E, N);
        p1.ProposalHashBlake2b.Should().Be(p2.ProposalHashBlake2b);
    }

    [Fact]
    public void Different_Kind_Different_Hash()
    {
        var p1 = TasteGate.Propose(Eval(), "k1", D, E, N);
        var p2 = TasteGate.Propose(Eval(), "k2", D, E, N);
        p1.ProposalHashBlake2b.Should().NotBe(p2.ProposalHashBlake2b);
    }

    [Fact]
    public void Never_Gates_Determinism_Always_True()
    {
        var p = TasteGate.Propose(Eval(), "k", D, E, N);
        p.NeverGatesDeterminism.Should().BeTrue();
    }
}
