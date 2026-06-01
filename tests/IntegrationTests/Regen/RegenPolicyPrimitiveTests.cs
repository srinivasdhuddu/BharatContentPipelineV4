// E8.R2 — Regen policy primitive tests.

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Regen.V1.Policy;
using Xunit;

namespace IntegrationTests.Regen;

[Trait("Phase", "Real-Regen-R2")]
public sealed class RegenPolicyPrimitiveTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static RegenPolicy Make(int max = 3, long thr = 500) =>
        RegenPolicySigner.Assemble("pol-1", max, thr);

    [Fact]
    public void Assemble_Sets_Schema()
    {
        var p = Make();
        p.Schema.Should().Be(RegenPolicy.SchemaTag);
        p.MaxAttempts.Should().Be(3);
        p.ThresholdMicro.Should().Be(500);
    }

    [Fact]
    public void Sign_And_Verify_Roundtrip()
    {
        var p = RegenPolicySigner.Sign(Make(), D, E, N);
        p.PolicyHashBlake2b.Should().NotBeEmpty();
        p.SignatureHex.Should().NotBeEmpty();
        RegenPolicySigner.Verify(p, E, N).Should().BeTrue();
    }

    [Fact]
    public void Tamper_Threshold_Fails_Verify()
    {
        var p = RegenPolicySigner.Sign(Make(), D, E, N);
        var tampered = p with { ThresholdMicro = 999 };
        RegenPolicySigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Unsigned_Verify_False()
    {
        RegenPolicySigner.Verify(Make(), E, N).Should().BeFalse();
    }

    [Fact]
    public void Determinism_Same_Inputs_Same_Sig()
    {
        var a = RegenPolicySigner.Sign(Make(), D, E, N);
        var b = RegenPolicySigner.Sign(Make(), D, E, N);
        a.PolicyHashBlake2b.Should().Be(b.PolicyHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Refusal_PolicyId_Empty()
    {
        Action a = () => RegenPolicySigner.Assemble("", 3, 1);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.reflect.regen.policy|policy-id-empty");
    }

    [Fact]
    public void Refusal_MaxAttempts_Must_Be_Three()
    {
        Action a2 = () => RegenPolicySigner.Assemble("p", 2, 1);
        a2.Should().Throw<InvalidOperationException>().WithMessage("cinema.reflect.regen.policy|max-attempts-invalid");
        Action a4 = () => RegenPolicySigner.Assemble("p", 4, 1);
        a4.Should().Throw<InvalidOperationException>().WithMessage("cinema.reflect.regen.policy|max-attempts-invalid");
    }

    [Fact]
    public void Refusal_Threshold_Negative()
    {
        Action a = () => RegenPolicySigner.Assemble("p", 3, -1);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.reflect.regen.policy|threshold-negative");
    }

    [Fact]
    public void Reason_Prefix()
    {
        RegenPolicySigner.Reason("foo").Should().Be("cinema.reflect.regen.policy|foo");
    }
}
