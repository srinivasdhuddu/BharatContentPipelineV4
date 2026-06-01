// E20.G5 — Canon gate proposal emission (KAN-303).

using System;
using System.Collections.Immutable;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.CanonGate.V1.Evaluate;
using SharedLibrary.Intelligence.CanonGate.V1.License;
using SharedLibrary.Intelligence.CanonGate.V1.Proposal;
using SharedLibrary.Intelligence.CanonGate.V1.Rule;
using Xunit;

namespace IntegrationTests.CanonGate;

[Trait("Phase", "Real-CanonGate-G5")]
public sealed class CanonGateProposalTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private static readonly byte[] Output = Encoding.UTF8.GetBytes("krishna-scene-frame-1");

    private static CanonRule Rule(string id, string subj, string pred, string obj, string sev) =>
        CanonRuleSigner.Sign(CanonRuleSigner.Assemble(id, subj, pred, obj, sev), D, E, N);

    private static LicenseChain Chain(string assetId) =>
        LicenseChainSigner.Sign(
            LicenseChainSigner.Assemble(assetId, ImmutableArray.Create(
                LicenseLinkSigner.Sign(LicenseLinkSigner.Assemble(assetId, "iss", "", "lic-001"), D, E, N)),
                E, N), D, E, N);

    private static CanonGateReceipt PassingReceipt() =>
        CanonGateEvaluator.Evaluate(
            ImmutableArray.Create(Rule("r1", "char.krishna", CanonRule.PredicateMustBe, "skin.blue", CanonRule.SeverityHard)),
            ImmutableArray.Create(new CanonFact("char.krishna", "skin.blue")),
            ImmutableArray.Create(Chain("a1")),
            Output, "job", 42L, D, E, N);

    private static CanonGateReceipt FailingReceipt() =>
        CanonGateEvaluator.Evaluate(
            ImmutableArray.Create(
                Rule("r1", "char.krishna", CanonRule.PredicateMustBe, "skin.blue", CanonRule.SeverityHard),
                Rule("r2", "char.krishna", CanonRule.PredicateMustNotBe, "skin.green", CanonRule.SeverityHard)),
            ImmutableArray.Create(new CanonFact("char.krishna", "skin.green")),
            ImmutableArray.Create(Chain("a1")),
            Output, "job", 42L, D, E, N);

    [Fact]
    public void Passing_Proposal_Verifies()
    {
        var p = CanonGateProposer.Propose(PassingReceipt(), D, E, N);
        CanonGateProposer.Verify(p, E, N).Should().BeTrue();
        p.Schema.Should().Be(CanonGateProposal.SchemaTag);
        p.Passed.Should().BeTrue();
    }

    [Fact]
    public void Failing_Proposal_Verifies_With_Hard_Fail()
    {
        var p = CanonGateProposer.Propose(FailingReceipt(), D, E, N);
        CanonGateProposer.Verify(p, E, N).Should().BeTrue();
        p.Passed.Should().BeFalse();
        p.CounterfactualReason.Should().Contain("hard-fail:true");
    }

    [Fact]
    public void Receipt_Hash_Bound_To_Proposal()
    {
        var r = PassingReceipt();
        var p = CanonGateProposer.Propose(r, D, E, N);
        p.ReceiptHashBlake2b.Should().Be(r.ReceiptHashBlake2b);
    }

    [Fact]
    public void Cil_NeverGatesDeterminism_True()
    {
        var p = CanonGateProposer.Propose(PassingReceipt(), D, E, N);
        p.NeverGatesDeterminism.Should().BeTrue();
    }

    [Fact]
    public void Cil_Counterfactual_Format()
    {
        var p = CanonGateProposer.Propose(PassingReceipt(), D, E, N);
        p.CounterfactualReason.Should().StartWith("cinema.gate.canon.proposal|passed:");
        p.CounterfactualReason.Should().Contain("violations:0");
        p.CounterfactualReason.Should().Contain("hard-fail:false");
    }

    [Fact]
    public void Failing_Violations_Count_Reflected()
    {
        var p = CanonGateProposer.Propose(FailingReceipt(), D, E, N);
        p.CounterfactualReason.Should().Contain("violations:2");
    }

    [Fact]
    public void Determinism_Repeat_Identical_Bytes()
    {
        var r = PassingReceipt();
        var a = CanonGateProposer.Propose(r, D, E, N);
        var b = CanonGateProposer.Propose(r, D, E, N);
        a.ProposalHashBlake2b.Should().Be(b.ProposalHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Refuses_Receipt_Unsigned()
    {
        var r = PassingReceipt() with { SignatureHex = "" };
        Action act = () => CanonGateProposer.Propose(r, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.gate.canon.proposal|receipt-unsigned");
    }

    [Fact]
    public void Tamper_Breaks_Verify()
    {
        var p = CanonGateProposer.Propose(PassingReceipt(), D, E, N);
        CanonGateProposer.Verify(p with { Passed = !p.Passed }, E, N).Should().BeFalse();
    }
}
