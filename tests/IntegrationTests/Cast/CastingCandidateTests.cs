// E19.K1 — Casting candidate primitive (KAN-).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cast.V1.Candidate;
using Xunit;

namespace IntegrationTests.Cast;

[Trait("Phase", "Real-Cast-K1")]
public sealed class CastingCandidateTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static CastingCandidate Signed() =>
        CastingCandidateSigner.Sign(
            CastingCandidateSigner.Assemble("c-krishna", "morph.divine", "voice.tenor", "temp.serene", 1_000_000L),
            D, E, N);

    [Fact]
    public void Signed_Verifies()
    {
        var c = Signed();
        CastingCandidateSigner.Verify(c, E, N).Should().BeTrue();
        c.Schema.Should().Be(CastingCandidate.SchemaTag);
    }

    [Fact]
    public void Refuses_Candidate_Id_Empty()
    {
        Action a = () => CastingCandidateSigner.Assemble("", "m", "v", "t", 0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cast.candidate|candidate-id-empty");
    }

    [Fact]
    public void Refuses_Morphology_Empty()
    {
        Action a = () => CastingCandidateSigner.Assemble("c", "", "v", "t", 0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cast.candidate|morphology-tag-empty");
    }

    [Fact]
    public void Refuses_Voice_Empty()
    {
        Action a = () => CastingCandidateSigner.Assemble("c", "m", "", "t", 0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cast.candidate|voice-tag-empty");
    }

    [Fact]
    public void Refuses_Temperament_Empty()
    {
        Action a = () => CastingCandidateSigner.Assemble("c", "m", "v", "", 0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cast.candidate|temperament-tag-empty");
    }

    [Fact]
    public void Refuses_Availability_Negative()
    {
        Action a = () => CastingCandidateSigner.Assemble("c", "m", "v", "t", -1);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cast.candidate|availability-negative");
    }

    [Fact]
    public void Different_Tags_Different_Hash()
    {
        var a = Signed();
        var b = CastingCandidateSigner.Sign(
            CastingCandidateSigner.Assemble("c-krishna", "morph.divine", "voice.tenor", "temp.fierce", 1_000_000L),
            D, E, N);
        a.CandidateHashBlake2b.Should().NotBe(b.CandidateHashBlake2b);
    }

    [Fact]
    public void Tamper_Breaks_Verify()
    {
        var c = Signed();
        CastingCandidateSigner.Verify(c with { VoiceTag = "voice.bass" }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Unsigned_Verify_False()
    {
        var c = Signed();
        CastingCandidateSigner.Verify(c with { SignatureHex = "" }, E, N).Should().BeFalse();
    }
}
