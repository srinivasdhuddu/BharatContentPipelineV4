// E20.G4 — Canon gate aggregate evaluation (KAN-302).

using System;
using System.Collections.Immutable;
using System.Numerics;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.CanonGate.V1.Evaluate;
using SharedLibrary.Intelligence.CanonGate.V1.License;
using SharedLibrary.Intelligence.CanonGate.V1.Rule;
using Xunit;

namespace IntegrationTests.CanonGate;

[Trait("Phase", "Real-CanonGate-G4")]
public sealed class CanonGateEvaluateTests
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
                LicenseLinkSigner.Sign(LicenseLinkSigner.Assemble(assetId, "iss.genesis", "", "lic-001"), D, E, N)),
                E, N), D, E, N);

    private static ImmutableArray<CanonRule> HeroRules() => ImmutableArray.Create(
        Rule("r-krishna-blue",  "char.krishna", CanonRule.PredicateMustBe,   "skin.blue",  CanonRule.SeverityHard),
        Rule("r-krishna-green", "char.krishna", CanonRule.PredicateMustNotBe, "skin.green", CanonRule.SeverityHard));

    private static ImmutableArray<CanonFact> GoodFacts() => ImmutableArray.Create(
        new CanonFact("char.krishna", "skin.blue"));

    private static ImmutableArray<CanonFact> BadFacts() => ImmutableArray.Create(
        new CanonFact("char.krishna", "skin.green"));

    private static ImmutableArray<LicenseChain> Chains() => ImmutableArray.Create(Chain("asset-krishna-1"));

    [Fact]
    public void Positive_Passes()
    {
        var r = CanonGateEvaluator.Evaluate(HeroRules(), GoodFacts(), Chains(), Output, "job-001", 42L, D, E, N);
        r.Passed.Should().BeTrue();
        r.ViolationsConcatenated.Should().BeEmpty();
        CanonGateEvaluator.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(CanonGateReceipt.SchemaTag);
    }

    [Fact]
    public void Hard_Violation_Fails()
    {
        var r = CanonGateEvaluator.Evaluate(HeroRules(), BadFacts(), Chains(), Output, "job-001", 42L, D, E, N);
        r.Passed.Should().BeFalse();
        // missing must-be (blue) and must-not-be triggered (green), sorted ordinal
        r.ViolationsConcatenated.Should().Be("r-krishna-blue|r-krishna-green");
    }

    [Fact]
    public void Soft_Violation_Still_Passes()
    {
        var softRule = Rule("r-soft", "char.krishna", CanonRule.PredicateMustBe, "halo.glow", CanonRule.SeveritySoft);
        var rules = HeroRules().Add(softRule);
        var r = CanonGateEvaluator.Evaluate(rules, GoodFacts(), Chains(), Output, "job-001", 42L, D, E, N);
        r.Passed.Should().BeTrue();
        r.ViolationsConcatenated.Should().Be("r-soft");
    }

    [Fact]
    public void Determinism_Repeat_Identical_Bytes()
    {
        var a = CanonGateEvaluator.Evaluate(HeroRules(), GoodFacts(), Chains(), Output, "job-001", 42L, D, E, N);
        var b = CanonGateEvaluator.Evaluate(HeroRules(), GoodFacts(), Chains(), Output, "job-001", 42L, D, E, N);
        a.ReceiptHashBlake2b.Should().Be(b.ReceiptHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Refuses_Rule_Unsigned()
    {
        var bad = ImmutableArray.Create(CanonRuleSigner.Assemble("r", "s", CanonRule.PredicateMustBe, "o", CanonRule.SeverityHard));
        Action act = () => CanonGateEvaluator.Evaluate(bad, GoodFacts(), Chains(), Output, "job", 0, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.gate.canon.evaluate|rule-unsigned");
    }

    [Fact]
    public void Refuses_Chain_Unsigned()
    {
        var badChain = LicenseChainSigner.Assemble("a", ImmutableArray.Create(
            LicenseLinkSigner.Sign(LicenseLinkSigner.Assemble("a", "iss", "", "lic"), D, E, N)), E, N);
        Action act = () => CanonGateEvaluator.Evaluate(HeroRules(), GoodFacts(), ImmutableArray.Create(badChain), Output, "job", 0, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.gate.canon.evaluate|chain-unsigned");
    }

    [Fact]
    public void Refuses_Rules_Default()
    {
        Action act = () => CanonGateEvaluator.Evaluate(default, GoodFacts(), Chains(), Output, "job", 0, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.gate.canon.evaluate|rules-default");
    }

    [Fact]
    public void Refuses_Facts_Default()
    {
        Action act = () => CanonGateEvaluator.Evaluate(HeroRules(), default, Chains(), Output, "job", 0, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.gate.canon.evaluate|facts-default");
    }

    [Fact]
    public void Refuses_Chains_Default()
    {
        Action act = () => CanonGateEvaluator.Evaluate(HeroRules(), GoodFacts(), default, Output, "job", 0, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.gate.canon.evaluate|chains-default");
    }

    [Fact]
    public void Watermark_Bound_To_Receipt()
    {
        var r = CanonGateEvaluator.Evaluate(HeroRules(), GoodFacts(), Chains(), Output, "job-001", 42L, D, E, N);
        r.WatermarkHashBlake2b.Should().NotBeEmpty();
        // changing seed produces different watermark
        var r2 = CanonGateEvaluator.Evaluate(HeroRules(), GoodFacts(), Chains(), Output, "job-001", 43L, D, E, N);
        r2.WatermarkHashBlake2b.Should().NotBe(r.WatermarkHashBlake2b);
    }
}

