// E1.T6 — D6.real Tier-A reseal (KAN-231). Closes KAN-182.

using System;
using System.Collections.Immutable;
using System.Linq;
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

[Trait("Phase", "Real-T6")]
public sealed class D6TierAResealTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private sealed record Bundle(
        ImmutableArray<TierAFrameProduction> FrameProds,
        TierAVoiceReceipt Voice,
        ImmutableArray<short> VoiceSamples,
        MusicCompositionReceipt Music,
        TierAShotReceipt Shot);

    private static MotifIdentity MotifFor(string motifId, string raga, string notes)
        => MotifIdentitySigner.Sign(
            new MotifIdentity(
                Schema: MotifIdentity.SchemaTag,
                MotifId: motifId, Name: "fixture",
                Raga: raga, Tala: "teen-taal",
                MoodTag: "devotional", IntentTag: "tier-a-shot",
                SourceFamily: "owned-ip.midi.v1",
                NotesCanonical: notes,
                MotifHashBlake2b: "", SignatureHex: ""),
            D, E, N);

    private static MusicCompositionReceipt BuildMusic(MotifIdentity motif, long seed)
    {
        var arr = MotifArrangementSigner.Sign(
            ProceduralOrchestrator.Arrange(motif, E, N, seed, 110, 2, 4), D, E, N);
        var stems = StemRenderer.Render(arr, E, N, 8000);
        var stemReceipt = StemRenderReceiptSigner.Sign(
            StemRenderReceiptSigner.Assemble(arr, stems), D, E, N);
        var policy = MixPolicySigner.Sign(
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
        var mixed = AdaptiveMixer.Mix(stems, policy, E, N);
        return MusicCompositionReceiptSigner.Sign(
            MusicCompositionReceiptSigner.Assemble(motif, arr, stemReceipt, policy, mixed),
            D, E, N);
    }

    private static Bundle BuildBundle(
        int frameCount = 3,
        long frameSeed0 = 11L,
        string transcript = "ॐ",
        string motifId = "krishna-flute-d6",
        string raga = "yaman",
        string notes = "Sa|Re|Ga|Ma|Pa|Dha|Ni|Sa")
    {
        var frameProducer = new FixtureTierAFrameProducer();
        var voiceProducer = new FixtureTierAVoiceProducer();

        var prods = ImmutableArray.CreateBuilder<TierAFrameProduction>(frameCount);
        for (int i = 0; i < frameCount; i++)
        {
            var unsigned = new TierAFrameRequest(
                Schema: TierAFrameRequest.SchemaTag,
                ShotId: "t02_s01",
                Prompt: $"frame-{i}",
                Seed: frameSeed0 + i,
                ModelTag: "gpt-image-1.5",
                WidthPx: 1024, HeightPx: 1024,
                RequestHashBlake2b: "", SignatureHex: "");
            var signed = TierAFrameRequestSigner.Sign(unsigned, D, E, N);
            prods.Add(frameProducer.Produce(signed, D, E, N));
        }

        var voiceReq = TierAVoiceRequestSigner.Sign(
            new TierAVoiceRequest(
                Schema: TierAVoiceRequest.SchemaTag,
                ShotId: "t02_s01",
                Transcript: transcript,
                LanguageTag: "hi-IN",
                VoiceTag: "indic-tts-female",
                Seed: 7L,
                SampleRateHz: 8000,
                RequestHashBlake2b: "", SignatureHex: ""),
            D, E, N);
        var voiceProd = voiceProducer.Produce(voiceReq, D, E, N);

        var music = BuildMusic(MotifFor(motifId, raga, notes), seed: 13L);

        var frameReceipts = prods.ToImmutable()
            .Select(p => p.SignedReceipt)
            .ToImmutableArray();

        var shot = TierAShotReceiptSigner.Sign(
            TierAShotReceiptSigner.Assemble("t02_s01", frameReceipts, voiceProd.SignedReceipt, music, E, N),
            D, E, N);

        return new Bundle(prods.ToImmutable(), voiceProd.SignedReceipt, voiceProd.Samples16, music, shot);
    }

    [Fact]
    public void Full_Chain_Verifies_End_To_End()
    {
        var b = BuildBundle();
        foreach (var p in b.FrameProds)
            TierAFrameReceiptSigner.Verify(p.SignedReceipt, E, N).Should().BeTrue();
        TierAVoiceReceiptSigner.Verify(b.Voice, E, N).Should().BeTrue();
        MusicCompositionReceiptSigner.Verify(b.Music, E, N).Should().BeTrue();
        TierAShotReceiptSigner.Verify(b.Shot, E, N).Should().BeTrue();
        b.Shot.FrameCount.Should().Be(3);
    }

    [Fact]
    public void Frame_Cache_RoundTrips_Receipt_And_Bytes()
    {
        var b = BuildBundle(frameCount: 2);
        var map = TierAFrameCache.Empty;
        for (int i = 0; i < b.FrameProds.Length; i++)
        {
            var p = b.FrameProds[i];
            var req = TierAFrameRequestSigner.Sign(
                new TierAFrameRequest(
                    Schema: TierAFrameRequest.SchemaTag,
                    ShotId: "t02_s01",
                    Prompt: $"frame-{i}",
                    Seed: 11L + i,
                    ModelTag: "gpt-image-1.5",
                    WidthPx: 1024, HeightPx: 1024,
                    RequestHashBlake2b: "", SignatureHex: ""),
                D, E, N);
            map = TierAFrameCache.Store(map, req, p.SignedReceipt, p.FrameBytes.ToArray(), E, N);
            TierAFrameCache.TryLookup(map, req.RequestHashBlake2b, E, N, out var entry).Should().BeTrue();
            entry!.Receipt.ReceiptHashBlake2b.Should().Be(p.SignedReceipt.ReceiptHashBlake2b);
            entry.FrameBytes.Length.Should().Be(p.FrameBytes.Length);
        }
    }

    [Fact]
    public void Is_Deterministic_For_Same_Inputs()
    {
        var a = BuildBundle();
        var c = BuildBundle();
        a.Shot.ReceiptHashBlake2b.Should().Be(c.Shot.ReceiptHashBlake2b);
        a.Shot.SignatureHex.Should().Be(c.Shot.SignatureHex);
        a.Shot.FrameReceiptsAggregateHashBlake2b.Should().Be(c.Shot.FrameReceiptsAggregateHashBlake2b);
        a.Shot.VoiceReceiptHashBlake2b.Should().Be(c.Shot.VoiceReceiptHashBlake2b);
        a.Shot.MusicCompositionReceiptHashBlake2b.Should().Be(c.Shot.MusicCompositionReceiptHashBlake2b);
    }

    [Fact]
    public void Frame_Seed_Change_Diverges_Shot()
    {
        var a = BuildBundle(frameSeed0: 11L);
        var b = BuildBundle(frameSeed0: 999L);
        a.Shot.FrameReceiptsAggregateHashBlake2b.Should().NotBe(b.Shot.FrameReceiptsAggregateHashBlake2b);
        a.Shot.ReceiptHashBlake2b.Should().NotBe(b.Shot.ReceiptHashBlake2b);
    }

    [Fact]
    public void Voice_Transcript_Change_Diverges_Shot()
    {
        var a = BuildBundle(transcript: "ॐ");
        var b = BuildBundle(transcript: "नमो");
        a.Shot.VoiceReceiptHashBlake2b.Should().NotBe(b.Shot.VoiceReceiptHashBlake2b);
        a.Shot.ReceiptHashBlake2b.Should().NotBe(b.Shot.ReceiptHashBlake2b);
    }

    [Fact]
    public void Music_Motif_Change_Diverges_Shot()
    {
        var a = BuildBundle(motifId: "krishna-flute-d6", raga: "yaman", notes: "Sa|Re|Ga|Ma|Pa|Dha|Ni|Sa");
        var b = BuildBundle(motifId: "rama-veena-d6", raga: "bhairavi", notes: "Sa|Re|Ga|Ma|Pa");
        a.Shot.MusicCompositionReceiptHashBlake2b.Should().NotBe(b.Shot.MusicCompositionReceiptHashBlake2b);
        a.Shot.ReceiptHashBlake2b.Should().NotBe(b.Shot.ReceiptHashBlake2b);
    }

    [Fact]
    public void Tamper_Frame_Receipt_Breaks_Reassembly()
    {
        var b = BuildBundle();
        var frames = b.FrameProds.Select(p => p.SignedReceipt).ToImmutableArray();
        var tampered = frames.SetItem(0, frames[0] with { ModelTag = "tampered" });
        Action act = () => TierAShotReceiptSigner.Assemble("t02_s01", tampered, b.Voice, b.Music, E, N);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.tier.a.real.shot.sign|frame-unsigned");
    }
}
