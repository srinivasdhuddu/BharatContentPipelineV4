// E19.K2 — Casting query primitive.

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cast.V1.Query;
using Xunit;

namespace IntegrationTests.Cast;

[Trait("Phase", "Real-Cast-K2")]
public sealed class CastingQueryTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static CastingQuery Signed() =>
        CastingQuerySigner.Sign(
            CastingQuerySigner.Assemble("q-hero", "morph.divine", "voice.tenor", "temp.serene"),
            D, E, N);

    [Fact]
    public void Signed_Verifies()
    {
        var q = Signed();
        CastingQuerySigner.Verify(q, E, N).Should().BeTrue();
        q.Schema.Should().Be(CastingQuery.SchemaTag);
    }

    [Fact]
    public void Refuses_Query_Id_Empty()
    {
        Action a = () => CastingQuerySigner.Assemble("", "m", "v", "t");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cast.query|query-id-empty");
    }

    [Fact]
    public void Refuses_Morphology_Empty()
    {
        Action a = () => CastingQuerySigner.Assemble("q", "", "v", "t");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cast.query|morphology-tag-empty");
    }

    [Fact]
    public void Refuses_Voice_Empty()
    {
        Action a = () => CastingQuerySigner.Assemble("q", "m", "", "t");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cast.query|voice-tag-empty");
    }

    [Fact]
    public void Refuses_Temperament_Empty()
    {
        Action a = () => CastingQuerySigner.Assemble("q", "m", "v", "");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cast.query|temperament-tag-empty");
    }

    [Fact]
    public void Different_Tags_Different_Hash()
    {
        var a = Signed();
        var b = CastingQuerySigner.Sign(
            CastingQuerySigner.Assemble("q-hero", "morph.divine", "voice.tenor", "temp.fierce"),
            D, E, N);
        a.QueryHashBlake2b.Should().NotBe(b.QueryHashBlake2b);
    }

    [Fact]
    public void Tamper_Breaks_Verify()
    {
        var q = Signed();
        CastingQuerySigner.Verify(q with { RequiredVoiceTag = "voice.bass" }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Unsigned_Verify_False()
    {
        var q = Signed();
        CastingQuerySigner.Verify(q with { SignatureHex = "" }, E, N).Should().BeFalse();
    }
}
