// E1.T5 — Tier-A shot assembler (KAN-230).

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Music.V1.Mix;
using SharedLibrary.Intelligence.Music.V1.Motif;
using SharedLibrary.Intelligence.Music.V1.Orchestrator;
using SharedLibrary.Intelligence.Music.V1.Receipt;
using SharedLibrary.Intelligence.Music.V1.Stem;
using SharedLibrary.Intelligence.Tiers.A.V1.Frame;
using SharedLibrary.Intelligence.Tiers.A.V1.Shot;
using SharedLibrary.Intelligence.Tiers.A.V1.Voice;
using Xunit;

namespace IntegrationTests.Tiers.A;

[Trait("Phase", "Real-T5")]
public sealed class TierAShotAssemblerTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private sealed record Bundle(
        ImmutableArray<TierAFrameReceipt> Frames,
        TierAVoiceReceipt Voice,
        MusicCompositionReceipt Music);

    private static Bundle BuildBundle(int frameCount = 3, long seed = 11L)
    {
        var frameProducer = new FixtureTierAFrameProducer();
        var voiceProducer = new FixtureTierAVoiceProducer();

        var frames = ImmutableArray.CreateBuilder<TierAFrameReceipt>(frameCount);
        for (int i = 0; i < frameCount; i++)
        {
            var unsigned = new TierAFrameRequest(
                Schema: TierAFrameRequest.SchemaTag,
                ShotId: "t02_s01",
                Prompt: $"frame-{i}",
                Seed: seed + i,
                ModelTag: "gpt-image-1.5",
                WidthPx: 1024, HeightPx: 1024,
                RequestHashBlake2b: "", SignatureHex: "");
            var signed = TierAFrameRequestSigner.Sign(unsigned, D, E, N);
            var prod = frameProducer.Produce(signed, D, E, N);
            frames.Add(prod.SignedReceipt);
        }

        var voiceReq = TierAVoiceRequestSigner.Sign(
            new TierAVoiceRequest(
                Schema: TierAVoiceRequest.SchemaTag,
                ShotId: "t02_s01",
                Transcript: "om",
                LanguageTag: "hi-IN",
                VoiceTag: "indic-tts-female",
                Seed: seed,
                SampleRateHz: 8000,
                RequestHashBlake2b: "", SignatureHex: ""),
            D, E, N);
        var voice = voiceProducer.Produce(voiceReq, D, E, N).SignedReceipt;

        // Build a tiny music composition (mirror E7.M6 helper pattern).
        var motif = MotifIdentitySigner.Sign(
            new MotifIdentity(
                Schema: MotifIdentity.SchemaTag,
                MotifId: "krishna-flute-d6", Name: "krishna flute",
                Raga: "yaman", Tala: "teen-taal",
                MoodTag: "devotional", IntentTag: "tier-a-shot",
                SourceFamily: "owned-ip.midi.v1",
                NotesCanonical: "Sa|Re|Ga|Ma|Pa|Dha|Ni|Sa",
                MotifHashBlake2b: "", SignatureHex: ""),
            D, E, N);
        var arr = MotifArrangementSigner.Sign(
            ProceduralOrchestrator.Arrange(motif, E, N, seed, 110, 2, 4), D, E, N);
        var stems = StemRenderer.Render(arr, E, N, 8000);
        var stemReceipt = StemRenderReceiptSigner.Sign(
            StemRenderReceiptSigner.Assemble(arr, stems), D, E, N);
        var mixPolicy = MixPolicySigner.Sign(
            new MixPolicy(
                Schema: MixPolicy.SchemaTag,
                StemGains: ImmutableArray.Create(
                    new StemGain(MotifArrangement.StemLead, 0),
                    new StemGain(MotifArrangement.StemPad, -3),
                    new StemGain(MotifArrangement.StemPerc, -6),
                    new StemGain(MotifArrangement.StemBass, -2)),
                MasterGainDb: -3,
                PolicyHashBlake2b: "", SignatureHex: ""),
            D, E, N);
        var mixed = AdaptiveMixer.Mix(stems, mixPolicy, E, N);
        var music = MusicCompositionReceiptSigner.Sign(
            MusicCompositionReceiptSigner.Assemble(motif, arr, stemReceipt, mixPolicy, mixed),
            D, E, N);

        return new Bundle(frames.ToImmutable(), voice, music);
    }

    [Fact]
    public void Assemble_Sign_Verify_True()
    {
        var b = BuildBundle();
        var shot = TierAShotReceiptSigner.Sign(
            TierAShotReceiptSigner.Assemble("t02_s01", b.Frames, b.Voice, b.Music, E, N), D, E, N);
        TierAShotReceiptSigner.Verify(shot, E, N).Should().BeTrue();
        shot.FrameCount.Should().Be(3);
        shot.ShotId.Should().Be("t02_s01");
    }

    [Fact]
    public void Refuses_Empty_Frames()
    {
        var b = BuildBundle();
        var act = () => TierAShotReceiptSigner.Assemble("t02", ImmutableArray<TierAFrameReceipt>.Empty, b.Voice, b.Music, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.a.real.shot.sign|frames-empty");
    }

    [Fact]
    public void Refuses_Default_Frames()
    {
        var b = BuildBundle();
        var act = () => TierAShotReceiptSigner.Assemble("t02", default, b.Voice, b.Music, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.a.real.shot.sign|frames-default");
    }

    [Fact]
    public void Refuses_Unsigned_Frame()
    {
        var b = BuildBundle();
        var tampered = b.Frames.SetItem(0, b.Frames[0] with { ModelTag = "tampered" });
        var act = () => TierAShotReceiptSigner.Assemble("t02", tampered, b.Voice, b.Music, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.a.real.shot.sign|frame-unsigned");
    }

    [Fact]
    public void Refuses_Unsigned_Voice()
    {
        var b = BuildBundle();
        var tamperedVoice = b.Voice with { VoiceTag = "tampered" };
        var act = () => TierAShotReceiptSigner.Assemble("t02", b.Frames, tamperedVoice, b.Music, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.a.real.shot.sign|voice-unsigned");
    }

    [Fact]
    public void Refuses_Unsigned_Music()
    {
        var b = BuildBundle();
        var tamperedMusic = b.Music with { MotifHashBlake2b = new string('0', 64) };
        var act = () => TierAShotReceiptSigner.Assemble("t02", b.Frames, b.Voice, tamperedMusic, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.a.real.shot.sign|music-unsigned");
    }

    [Fact]
    public void Tamper_Any_Chained_Hash_Breaks_Verify()
    {
        var b = BuildBundle();
        var shot = TierAShotReceiptSigner.Sign(
            TierAShotReceiptSigner.Assemble("t02_s01", b.Frames, b.Voice, b.Music, E, N), D, E, N);
        TierAShotReceiptSigner.Verify(shot with { FrameReceiptsAggregateHashBlake2b = new string('0', 64) }, E, N).Should().BeFalse();
        TierAShotReceiptSigner.Verify(shot with { VoiceReceiptHashBlake2b = new string('0', 64) }, E, N).Should().BeFalse();
        TierAShotReceiptSigner.Verify(shot with { MusicCompositionReceiptHashBlake2b = new string('0', 64) }, E, N).Should().BeFalse();
        TierAShotReceiptSigner.Verify(shot with { FrameCount = 99 }, E, N).Should().BeFalse();
        TierAShotReceiptSigner.Verify(shot with { ShotId = "other" }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Is_Deterministic_For_Same_Inputs()
    {
        var b = BuildBundle();
        var a = TierAShotReceiptSigner.Sign(
            TierAShotReceiptSigner.Assemble("t02_s01", b.Frames, b.Voice, b.Music, E, N), D, E, N);
        var c = TierAShotReceiptSigner.Sign(
            TierAShotReceiptSigner.Assemble("t02_s01", b.Frames, b.Voice, b.Music, E, N), D, E, N);
        a.ReceiptHashBlake2b.Should().Be(c.ReceiptHashBlake2b);
        a.SignatureHex.Should().Be(c.SignatureHex);
    }

    [Fact]
    public void Frame_Order_Changes_Aggregate_Hash()
    {
        var b = BuildBundle();
        var reversed = b.Frames.Reverse().ToImmutableArray();
        var a = TierAShotReceiptSigner.Assemble("t02_s01", b.Frames, b.Voice, b.Music, E, N);
        var r = TierAShotReceiptSigner.Assemble("t02_s01", reversed, b.Voice, b.Music, E, N);
        a.FrameReceiptsAggregateHashBlake2b.Should().NotBe(r.FrameReceiptsAggregateHashBlake2b);
    }
}
