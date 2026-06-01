// E1.T4 — Tier-A voice adapter (fixture) (KAN-229).

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Tiers.A.V1.Voice;
using Xunit;

namespace IntegrationTests.Tiers.A;

[Trait("Phase", "Real-T4")]
public sealed class TierAVoiceTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TierAVoiceRequest UnsignedRequest(long seed = 7L, int rate = 8000, string voiceTag = "indic-tts-female") => new(
        Schema: TierAVoiceRequest.SchemaTag,
        ShotId: "t02_s01",
        Transcript: "ॐ नमो भगवते वासुदेवाय",
        LanguageTag: "hi-IN",
        VoiceTag: voiceTag,
        Seed: seed,
        SampleRateHz: rate,
        RequestHashBlake2b: "",
        SignatureHex: "");

    [Fact]
    public void Request_Sign_Verify_True_And_Tamper_Breaks()
    {
        var signed = TierAVoiceRequestSigner.Sign(UnsignedRequest(), D, E, N);
        TierAVoiceRequestSigner.Verify(signed, E, N).Should().BeTrue();
        TierAVoiceRequestSigner.Verify(signed with { Transcript = "tampered" }, E, N).Should().BeFalse();
        TierAVoiceRequestSigner.Verify(signed with { Seed = 8L }, E, N).Should().BeFalse();
        TierAVoiceRequestSigner.Verify(signed with { LanguageTag = "ta-IN" }, E, N).Should().BeFalse();
        TierAVoiceRequestSigner.Verify(signed with { VoiceTag = "x" }, E, N).Should().BeFalse();
        TierAVoiceRequestSigner.Verify(signed with { SampleRateHz = 16000 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Receipt_Assemble_Refuses_Unsigned_Request()
    {
        var unsigned = UnsignedRequest();
        var samples = ImmutableArray.Create(new short[] { 1, 2, 3 });
        var act = () => TierAVoiceReceiptSigner.Assemble(unsigned, samples, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.a.real.voice.receipt.sign|request-unsigned");
    }

    [Fact]
    public void Receipt_Sign_Verify_True_And_Tamper_Breaks()
    {
        var signed = TierAVoiceRequestSigner.Sign(UnsignedRequest(), D, E, N);
        var samples = ImmutableArray.Create(new short[] { 1, 2, 3, 4 });
        var rec = TierAVoiceReceiptSigner.Sign(
            TierAVoiceReceiptSigner.Assemble(signed, samples, E, N), D, E, N);
        TierAVoiceReceiptSigner.Verify(rec, E, N).Should().BeTrue();
        TierAVoiceReceiptSigner.Verify(rec with { RequestHashBlake2b = new string('0', 64) }, E, N).Should().BeFalse();
        TierAVoiceReceiptSigner.Verify(rec with { AudioBytesHashBlake2b = new string('0', 64) }, E, N).Should().BeFalse();
        TierAVoiceReceiptSigner.Verify(rec with { VoiceTag = "other" }, E, N).Should().BeFalse();
        TierAVoiceReceiptSigner.Verify(rec with { LanguageTag = "ta-IN" }, E, N).Should().BeFalse();
        TierAVoiceReceiptSigner.Verify(rec with { SampleRateHz = 16000 }, E, N).Should().BeFalse();
        TierAVoiceReceiptSigner.Verify(rec with { SampleCount = 100 }, E, N).Should().BeFalse();
        TierAVoiceReceiptSigner.Verify(rec with { Channels = 2 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Fixture_Producer_Refuses_Unsigned()
    {
        var p = new FixtureTierAVoiceProducer();
        var act = () => p.Produce(UnsignedRequest(), D, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.a.real.voice.producer|request-unsigned");
    }

    [Fact]
    public void Fixture_Producer_Deterministic_For_Same_Request()
    {
        var p = new FixtureTierAVoiceProducer();
        var signed = TierAVoiceRequestSigner.Sign(UnsignedRequest(), D, E, N);
        var a = p.Produce(signed, D, E, N);
        var b = p.Produce(signed, D, E, N);
        a.Samples16.ToArray().Should().BeEquivalentTo(b.Samples16.ToArray());
        a.SignedReceipt.ReceiptHashBlake2b.Should().Be(b.SignedReceipt.ReceiptHashBlake2b);
        a.SignedReceipt.AudioBytesHashBlake2b.Should().Be(b.SignedReceipt.AudioBytesHashBlake2b);
    }

    [Fact]
    public void Different_Seeds_Yield_Different_Samples()
    {
        var p = new FixtureTierAVoiceProducer();
        var s1 = TierAVoiceRequestSigner.Sign(UnsignedRequest(seed: 1L), D, E, N);
        var s2 = TierAVoiceRequestSigner.Sign(UnsignedRequest(seed: 2L), D, E, N);
        var a = p.Produce(s1, D, E, N);
        var b = p.Produce(s2, D, E, N);
        a.SignedReceipt.AudioBytesHashBlake2b.Should().NotBe(b.SignedReceipt.AudioBytesHashBlake2b);
        a.Samples16.ToArray().Should().NotBeEquivalentTo(b.Samples16.ToArray());
    }

    [Fact]
    public void Receipt_Bookkeeping_Matches_Request_And_One_Second_Of_Audio()
    {
        var p = new FixtureTierAVoiceProducer();
        var signed = TierAVoiceRequestSigner.Sign(UnsignedRequest(rate: 8000), D, E, N);
        var prod = p.Produce(signed, D, E, N);
        prod.SignedReceipt.Channels.Should().Be(1);
        prod.SignedReceipt.SampleRateHz.Should().Be(8000);
        prod.SignedReceipt.SampleCount.Should().Be(8000); // exactly 1 second
        prod.SignedReceipt.VoiceTag.Should().Be(signed.VoiceTag);
        prod.SignedReceipt.LanguageTag.Should().Be(signed.LanguageTag);
        prod.SignedReceipt.RequestHashBlake2b.Should().Be(signed.RequestHashBlake2b);
        prod.Samples16.Length.Should().Be(8000);
    }

    [Fact]
    public void Samples_Are_Within_NoClip_Range()
    {
        var p = new FixtureTierAVoiceProducer();
        var signed = TierAVoiceRequestSigner.Sign(UnsignedRequest(), D, E, N);
        var prod = p.Produce(signed, D, E, N);
        foreach (var s in prod.Samples16)
        {
            s.Should().BeGreaterThanOrEqualTo((short)-12000);
            s.Should().BeLessThanOrEqualTo((short)12000);
        }
    }
}
