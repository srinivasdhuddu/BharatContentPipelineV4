// E20.G1 — Canon rule primitive (KAN-299).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.CanonGate.V1.Rule;
using Xunit;

namespace IntegrationTests.CanonGate;

[Trait("Phase", "Real-CanonGate-G1")]
public sealed class CanonRuleTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static CanonRule Signed() =>
        CanonRuleSigner.Sign(
            CanonRuleSigner.Assemble("r-krishna-blue", "char.krishna", CanonRule.PredicateMustBe, "skin.blue", CanonRule.SeverityHard),
            D, E, N);

    [Fact]
    public void Signed_Verifies()
    {
        var r = Signed();
        CanonRuleSigner.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(CanonRule.SchemaTag);
    }

    [Fact]
    public void Refuses_Rule_Id_Empty()
    {
        Action a = () => CanonRuleSigner.Assemble("", "s", CanonRule.PredicateMustBe, "o", CanonRule.SeverityHard);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.gate.canon.rule|rule-id-empty");
    }

    [Fact]
    public void Refuses_Subject_Empty()
    {
        Action a = () => CanonRuleSigner.Assemble("r", "", CanonRule.PredicateMustBe, "o", CanonRule.SeverityHard);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.gate.canon.rule|subject-empty");
    }

    [Fact]
    public void Refuses_Predicate_Invalid()
    {
        Action a = () => CanonRuleSigner.Assemble("r", "s", "could-be", "o", CanonRule.SeverityHard);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.gate.canon.rule|predicate-invalid");
    }

    [Fact]
    public void Refuses_Object_Empty()
    {
        Action a = () => CanonRuleSigner.Assemble("r", "s", CanonRule.PredicateMustBe, "", CanonRule.SeverityHard);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.gate.canon.rule|object-empty");
    }

    [Fact]
    public void Refuses_Severity_Invalid()
    {
        Action a = () => CanonRuleSigner.Assemble("r", "s", CanonRule.PredicateMustBe, "o", "medium");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.gate.canon.rule|severity-invalid");
    }

    [Fact]
    public void Different_Object_Different_Hash()
    {
        var a = Signed();
        var b = CanonRuleSigner.Sign(
            CanonRuleSigner.Assemble("r-krishna-blue", "char.krishna", CanonRule.PredicateMustBe, "skin.green", CanonRule.SeverityHard),
            D, E, N);
        a.RuleHashBlake2b.Should().NotBe(b.RuleHashBlake2b);
    }

    [Fact]
    public void Tamper_Breaks_Verify()
    {
        var r = Signed();
        CanonRuleSigner.Verify(r with { Object = "skin.green" }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Unsigned_Verify_False()
    {
        var r = Signed();
        CanonRuleSigner.Verify(r with { SignatureHex = "" }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Predicate_MustNotBe_Also_Valid()
    {
        var r = CanonRuleSigner.Sign(
            CanonRuleSigner.Assemble("r", "char.krishna", CanonRule.PredicateMustNotBe, "skin.green", CanonRule.SeverityHard),
            D, E, N);
        CanonRuleSigner.Verify(r, E, N).Should().BeTrue();
    }
}
