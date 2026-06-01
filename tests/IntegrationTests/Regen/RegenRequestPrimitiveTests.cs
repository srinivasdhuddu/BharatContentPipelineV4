// E8.R1 — Regen request primitive tests.

using System;
using System.Numerics;
using System.Text.Json;
using FluentAssertions;
using SharedLibrary.Intelligence.Regen.V1.Request;
using Xunit;

namespace IntegrationTests.Regen;

[Trait("Phase", "Real-Regen-R1")]
public sealed class RegenRequestPrimitiveTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static RegenRequest Make(int attempts = 1, long score = 100, long thr = 500) =>
        RegenRequestSigner.Assemble("req-1", "score.canon", "prev-hash-abc", attempts, score, thr);

    [Fact]
    public void Assemble_Sets_Schema_And_Defaults_Empty_Hash_Sig()
    {
        var r = Make();
        r.Schema.Should().Be(RegenRequest.SchemaTag);
        r.RequestHashBlake2b.Should().BeEmpty();
        r.SignatureHex.Should().BeEmpty();
        r.AttemptCount.Should().Be(1);
        r.Axis.Should().Be("score.canon");
    }

    [Fact]
    public void Sign_Populates_Hash_And_Signature()
    {
        var r = RegenRequestSigner.Sign(Make(), D, E, N);
        r.RequestHashBlake2b.Should().NotBeEmpty();
        r.SignatureHex.Should().NotBeEmpty();
        RegenRequestSigner.Verify(r, E, N).Should().BeTrue();
    }

    [Fact]
    public void Verify_Detects_Tamper()
    {
        var r = RegenRequestSigner.Sign(Make(), D, E, N);
        var tampered = r with { ScoreMicro = 999 };
        RegenRequestSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Verify_Returns_False_When_Unsigned()
    {
        RegenRequestSigner.Verify(Make(), E, N).Should().BeFalse();
    }

    [Fact]
    public void Determinism_Same_Inputs_Yield_Same_Hash()
    {
        var a = RegenRequestSigner.Sign(Make(), D, E, N);
        var b = RegenRequestSigner.Sign(Make(), D, E, N);
        a.RequestHashBlake2b.Should().Be(b.RequestHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Refusals_All_Seven()
    {
        Action a1 = () => RegenRequestSigner.Assemble("", "x", "p", 1, 1, 1);
        a1.Should().Throw<InvalidOperationException>().WithMessage("cinema.reflect.regen.request|request-id-empty");
        Action a2 = () => RegenRequestSigner.Assemble("r", "", "p", 1, 1, 1);
        a2.Should().Throw<InvalidOperationException>().WithMessage("cinema.reflect.regen.request|axis-empty");
        Action a3 = () => RegenRequestSigner.Assemble("r", "x", "", 1, 1, 1);
        a3.Should().Throw<InvalidOperationException>().WithMessage("cinema.reflect.regen.request|previous-hash-empty");
        Action a4 = () => RegenRequestSigner.Assemble("r", "x", "p", -1, 1, 1);
        a4.Should().Throw<InvalidOperationException>().WithMessage("cinema.reflect.regen.request|attempt-negative");
        Action a5 = () => RegenRequestSigner.Assemble("r", "x", "p", 4, 1, 1);
        a5.Should().Throw<InvalidOperationException>().WithMessage("cinema.reflect.regen.request|attempt-over-max");
        Action a6 = () => RegenRequestSigner.Assemble("r", "x", "p", 1, -1, 1);
        a6.Should().Throw<InvalidOperationException>().WithMessage("cinema.reflect.regen.request|score-negative");
        Action a7 = () => RegenRequestSigner.Assemble("r", "x", "p", 1, 1, -1);
        a7.Should().Throw<InvalidOperationException>().WithMessage("cinema.reflect.regen.request|threshold-negative");
    }

    [Fact]
    public void Reason_Has_Namespace_Prefix()
    {
        RegenRequestSigner.Reason("foo").Should().Be("cinema.reflect.regen.request|foo");
    }

    [Fact]
    public void Canonical_Json_Strips_Hash_And_Signature()
    {
        var signed = RegenRequestSigner.Sign(Make(), D, E, N);
        var json = System.Text.Encoding.UTF8.GetString(RegenRequestSigner.CanonicalJson(signed));
        using var doc = JsonDocument.Parse(json);
        doc.RootElement.GetProperty("RequestHashBlake2b").GetString().Should().BeEmpty();
        doc.RootElement.GetProperty("SignatureHex").GetString().Should().BeEmpty();
    }

    [Fact]
    public void MaxAttempts_Boundary_Three_Accepted()
    {
        var r = RegenRequestSigner.Assemble("r", "x", "p", 3, 1, 1);
        r.AttemptCount.Should().Be(3);
    }
}
