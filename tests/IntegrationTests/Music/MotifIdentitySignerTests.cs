// E7.M1 — MotifIdentitySigner tests (KAN-220).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Music.V1.Motif;
using Xunit;

namespace IntegrationTests.Music;

[Trait("Phase", "Real-M1")]
public sealed class MotifIdentitySignerTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static MotifIdentity Sample(string motifId = "krishna-flute-v1") => new(
        Schema: MotifIdentity.SchemaTag,
        MotifId: motifId,
        Name: "Krishna's flute call",
        Raga: "yaman",
        Tala: "teen-taal",
        MoodTag: "devotional",
        IntentTag: "introduce-hero",
        SourceFamily: "owned-ip.midi.v1",
        NotesCanonical: "Ni|Re|Ga|Ma#|Pa|Dha|Ni|Sa",
        MotifHashBlake2b: "",
        SignatureHex: "");

    [Fact]
    public void Sign_PopulatesHashAndSignature()
    {
        var signed = MotifIdentitySigner.Sign(Sample(), D, E, N);
        signed.MotifHashBlake2b.Should().NotBeNullOrEmpty();
        signed.SignatureHex.Should().NotBeNullOrEmpty();
        signed.MotifHashBlake2b.Length.Should().Be(64); // 32 bytes hex
    }

    [Fact]
    public void SignVerify_Roundtrip_True()
    {
        var signed = MotifIdentitySigner.Sign(Sample(), D, E, N);
        MotifIdentitySigner.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact]
    public void Sign_Twice_YieldsSame_Signature_Deterministic()
    {
        var s1 = MotifIdentitySigner.Sign(Sample(), D, E, N);
        var s2 = MotifIdentitySigner.Sign(Sample(), D, E, N);
        s1.MotifHashBlake2b.Should().Be(s2.MotifHashBlake2b);
        s1.SignatureHex.Should().Be(s2.SignatureHex);
    }

    [Fact]
    public void CanonicalJson_StripsHashAndSig_ByteStable()
    {
        var a = MotifIdentitySigner.CanonicalJson(Sample());
        var signed = MotifIdentitySigner.Sign(Sample(), D, E, N);
        var b = MotifIdentitySigner.CanonicalJson(signed);
        a.Should().BeEquivalentTo(b);
    }

    [Fact]
    public void Verify_Tamper_MotifId_False()
    {
        var signed = MotifIdentitySigner.Sign(Sample(), D, E, N);
        var tampered = signed with { MotifId = "krishna-flute-v2" };
        MotifIdentitySigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Verify_Tamper_Name_False()
    {
        var signed = MotifIdentitySigner.Sign(Sample(), D, E, N);
        var tampered = signed with { Name = "Arjuna's resolve" };
        MotifIdentitySigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Verify_Tamper_Raga_False()
    {
        var signed = MotifIdentitySigner.Sign(Sample(), D, E, N);
        var tampered = signed with { Raga = "bhairavi" };
        MotifIdentitySigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Verify_Tamper_Tala_False()
    {
        var signed = MotifIdentitySigner.Sign(Sample(), D, E, N);
        var tampered = signed with { Tala = "ek-taal" };
        MotifIdentitySigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Verify_Tamper_Mood_False()
    {
        var signed = MotifIdentitySigner.Sign(Sample(), D, E, N);
        var tampered = signed with { MoodTag = "tragic" };
        MotifIdentitySigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Verify_Tamper_Intent_False()
    {
        var signed = MotifIdentitySigner.Sign(Sample(), D, E, N);
        var tampered = signed with { IntentTag = "battle-call" };
        MotifIdentitySigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Verify_Tamper_SourceFamily_False()
    {
        var signed = MotifIdentitySigner.Sign(Sample(), D, E, N);
        var tampered = signed with { SourceFamily = "stolen-ip.midi.v1" };
        MotifIdentitySigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Verify_Tamper_Notes_False()
    {
        var signed = MotifIdentitySigner.Sign(Sample(), D, E, N);
        var tampered = signed with { NotesCanonical = "Sa|Re|Ga" };
        MotifIdentitySigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Verify_Tamper_Signature_False()
    {
        var signed = MotifIdentitySigner.Sign(Sample(), D, E, N);
        var tampered = signed with { SignatureHex = "DEADBEEF" };
        MotifIdentitySigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Verify_EmptyHash_False()
    {
        var signed = MotifIdentitySigner.Sign(Sample(), D, E, N);
        var tampered = signed with { MotifHashBlake2b = "" };
        MotifIdentitySigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Verify_WrongExponent_False()
    {
        var signed = MotifIdentitySigner.Sign(Sample(), D, E, N);
        MotifIdentitySigner.Verify(signed, 19, N).Should().BeFalse();
    }

    [Fact]
    public void Sign_NullMotif_Throws()
    {
        FluentActions.Invoking(() => MotifIdentitySigner.Sign(null!, D, E, N))
            .Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Verify_NullMotif_Throws()
    {
        FluentActions.Invoking(() => MotifIdentitySigner.Verify(null!, E, N))
            .Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Reason_Helper_PrefixesNs()
    {
        MotifIdentitySigner.Reason("ok").Should().Be("cinema.music.real.motif.sign|ok");
    }

    [Fact]
    public void Sign_DifferentMotifId_DifferentSignature()
    {
        var s1 = MotifIdentitySigner.Sign(Sample("a"), D, E, N);
        var s2 = MotifIdentitySigner.Sign(Sample("b"), D, E, N);
        s1.MotifHashBlake2b.Should().NotBe(s2.MotifHashBlake2b);
        s1.SignatureHex.Should().NotBe(s2.SignatureHex);
    }
}
