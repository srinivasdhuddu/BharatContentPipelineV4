// E20.G6 — Canon gate reseal end-to-end (KAN-Pending).

using System;
using System.Collections.Immutable;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.CanonGate.V1.Evaluate;
using SharedLibrary.Intelligence.CanonGate.V1.License;
using SharedLibrary.Intelligence.CanonGate.V1.Proposal;
using SharedLibrary.Intelligence.CanonGate.V1.Rule;
using SharedLibrary.Intelligence.CanonGate.V1.Watermark;
using Xunit;

namespace IntegrationTests.CanonGate;

[Trait("Phase", "Real-CanonGate-G6")]
public sealed class CanonGateResealTests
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
                LicenseLinkSigner.Sign(LicenseLinkSigner.Assemble(assetId, "iss.genesis", "", "lic-001"), D, E, N),
                LicenseLinkSigner.Sign(LicenseLinkSigner.Assemble(assetId, "iss.studio", "lic-001", "lic-002"), D, E, N)),
                E, N), D, E, N);

    private static ImmutableArray<CanonRule> KrishnaRules() => ImmutableArray.Create(
        Rule("r-must-blue",   "char.krishna", CanonRule.PredicateMustBe,    "skin.blue",   CanonRule.SeverityHard),
        Rule("r-not-green",   "char.krishna", CanonRule.PredicateMustNotBe, "skin.green",  CanonRule.SeverityHard),
        Rule("r-soft-halo",   "char.krishna", CanonRule.PredicateMustBe,    "halo.glow",   CanonRule.SeveritySoft));

    private static ImmutableArray<LicenseChain> Chains() => ImmutableArray.Create(Chain("asset-krishna-1"));

    [Fact]
    public void Positive_Pipeline_Receipt_To_Proposal_Pass()
    {
        var facts = ImmutableArray.Create(
            new CanonFact("char.krishna", "skin.blue"),
            new CanonFact("char.krishna", "halo.glow"));
        var receipt = CanonGateEvaluator.Evaluate(KrishnaRules(), facts, Chains(), Output, "job-001", 42L, D, E, N);
        var proposal = CanonGateProposer.Propose(receipt, D, E, N);
        receipt.Passed.Should().BeTrue();
        proposal.Passed.Should().BeTrue();
        CanonGateProposer.Verify(proposal, E, N).Should().BeTrue();
    }

    [Fact]
    public void Negative_Hard_Fail_No_Regen()
    {
        var facts = ImmutableArray.Create(new CanonFact("char.krishna", "skin.green"));
        var receipt = CanonGateEvaluator.Evaluate(KrishnaRules(), facts, Chains(), Output, "job-001", 42L, D, E, N);
        receipt.Passed.Should().BeFalse();
        var proposal = CanonGateProposer.Propose(receipt, D, E, N);
        proposal.Passed.Should().BeFalse();
        proposal.CounterfactualReason.Should().Contain("hard-fail:true");
    }

    [Fact]
    public void Soft_Only_Passes_With_Violation_Listed()
    {
        var facts = ImmutableArray.Create(new CanonFact("char.krishna", "skin.blue"));
        var receipt = CanonGateEvaluator.Evaluate(KrishnaRules(), facts, Chains(), Output, "job-001", 42L, D, E, N);
        receipt.Passed.Should().BeTrue();
        receipt.ViolationsConcatenated.Should().Be("r-soft-halo");
        var proposal = CanonGateProposer.Propose(receipt, D, E, N);
        proposal.CounterfactualReason.Should().Contain("violations:1");
        proposal.CounterfactualReason.Should().Contain("hard-fail:false");
    }

    [Fact]
    public void Watermark_Embedded_And_Deterministic()
    {
        var facts = ImmutableArray.Create(new CanonFact("char.krishna", "skin.blue"), new CanonFact("char.krishna", "halo.glow"));
        var a = CanonGateEvaluator.Evaluate(KrishnaRules(), facts, Chains(), Output, "job-001", 42L, D, E, N);
        var b = CanonGateEvaluator.Evaluate(KrishnaRules(), facts, Chains(), Output, "job-001", 42L, D, E, N);
        a.WatermarkHashBlake2b.Should().Be(b.WatermarkHashBlake2b);
        var expected = Convert.ToHexString(CanonWatermarkSigner.Compute(Output, "job-001", 42L));
        a.WatermarkHashBlake2b.Should().Be(expected);
    }

    [Fact]
    public void License_Chain_Verified_In_Pipeline()
    {
        var facts = ImmutableArray.Create(new CanonFact("char.krishna", "skin.blue"), new CanonFact("char.krishna", "halo.glow"));
        var receipt = CanonGateEvaluator.Evaluate(KrishnaRules(), facts, Chains(), Output, "job-001", 42L, D, E, N);
        receipt.AssetsHashBlake2b.Should().NotBeEmpty();
        // tampered chain rejected
        var bad = Chains()[0] with { AssetId = "tampered" };
        Action act = () => CanonGateEvaluator.Evaluate(KrishnaRules(), facts, ImmutableArray.Create(bad), Output, "job-001", 42L, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.gate.canon.evaluate|chain-unsigned");
    }

    [Fact]
    public void All_Schemas_Consistent()
    {
        var facts = ImmutableArray.Create(new CanonFact("char.krishna", "skin.blue"), new CanonFact("char.krishna", "halo.glow"));
        var receipt = CanonGateEvaluator.Evaluate(KrishnaRules(), facts, Chains(), Output, "job-001", 42L, D, E, N);
        var proposal = CanonGateProposer.Propose(receipt, D, E, N);
        KrishnaRules()[0].Schema.Should().Be(CanonRule.SchemaTag);
        Chains()[0].Schema.Should().Be(LicenseChain.SchemaTag);
        receipt.Schema.Should().Be(CanonGateReceipt.SchemaTag);
        proposal.Schema.Should().Be(CanonGateProposal.SchemaTag);
    }

    [Fact]
    public void Determinism_Pipeline_Repeat_Identical_Bytes()
    {
        var facts = ImmutableArray.Create(new CanonFact("char.krishna", "skin.blue"), new CanonFact("char.krishna", "halo.glow"));
        var receiptA = CanonGateEvaluator.Evaluate(KrishnaRules(), facts, Chains(), Output, "job-001", 42L, D, E, N);
        var receiptB = CanonGateEvaluator.Evaluate(KrishnaRules(), facts, Chains(), Output, "job-001", 42L, D, E, N);
        var pA = CanonGateProposer.Propose(receiptA, D, E, N);
        var pB = CanonGateProposer.Propose(receiptB, D, E, N);
        pA.ProposalHashBlake2b.Should().Be(pB.ProposalHashBlake2b);
        pA.SignatureHex.Should().Be(pB.SignatureHex);
    }

    [Fact]
    public void Cil_NeverGatesDeterminism_End_To_End()
    {
        var facts = ImmutableArray.Create(new CanonFact("char.krishna", "skin.blue"), new CanonFact("char.krishna", "halo.glow"));
        var receipt = CanonGateEvaluator.Evaluate(KrishnaRules(), facts, Chains(), Output, "job-001", 42L, D, E, N);
        var proposal = CanonGateProposer.Propose(receipt, D, E, N);
        proposal.NeverGatesDeterminism.Should().BeTrue();
    }

    [Fact]
    public void Violations_Sorted_Ordinal()
    {
        var manyRules = ImmutableArray.Create(
            Rule("r-zzz", "char.krishna", CanonRule.PredicateMustBe, "skin.blue", CanonRule.SeverityHard),
            Rule("r-aaa", "char.krishna", CanonRule.PredicateMustBe, "halo.glow", CanonRule.SeverityHard));
        var facts = ImmutableArray<CanonFact>.Empty;
        var receipt = CanonGateEvaluator.Evaluate(manyRules, facts, Chains(), Output, "job", 0, D, E, N);
        // both should fail; ordinal asc means r-aaa first
        receipt.ViolationsConcatenated.Should().Be("r-aaa|r-zzz");
    }
}
