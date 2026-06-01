// E7.M6 — D6.music composition reseal (KAN-225, closes KAN-178).
//
// Ties the four signed music layers (motif → arrangement → stems →
// mix → audio + receipt v1) into a single end-to-end composition.
// Mirrors the D6.real asset-ledger reseal pattern from KAN-219.
//
// Honest scope: composition test only. No production-pipeline
// wiring; that is operator-boundary work explicitly deferred.

using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Music.V1.Mix;
using SharedLibrary.Intelligence.Music.V1.Motif;
using SharedLibrary.Intelligence.Music.V1.Orchestrator;
using SharedLibrary.Intelligence.Music.V1.Receipt;
using SharedLibrary.Intelligence.Music.V1.Stem;
using Xunit;

namespace IntegrationTests.Music;

[Trait("Phase", "Real-M6")]
public sealed class D6MusicCompositionResealTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const int Rate = 8000;

    private sealed record Bundle(
        MotifIdentity Motif,
        MotifArrangement Arrangement,
        ImmutableArray<StemBuffer> Stems,
        StemRenderReceipt StemReceipt,
        MixPolicy MixPolicy,
        MixedBuffer Mixed,
        MusicCompositionReceipt CompositionReceipt);

    private static Bundle BuildBundle(long seed = 42L)
    {
        var motif = MotifIdentitySigner.Sign(
            new MotifIdentity(
                Schema: MotifIdentity.SchemaTag,
                MotifId: "krishna-flute-d6", Name: "krishna flute (D6 reseal)",
                Raga: "yaman", Tala: "teen-taal",
                MoodTag: "devotional", IntentTag: "d6-procedural-gradient",
                SourceFamily: "owned-ip.midi.v1",
                NotesCanonical: "Sa|Re|Ga|Ma|Pa|Dha|Ni|Sa",
                MotifHashBlake2b: "", SignatureHex: ""),
            D, E, N);

        var arr = MotifArrangementSigner.Sign(
            ProceduralOrchestrator.Arrange(motif, E, N, seed, 110, 2, 4),
            D, E, N);

        var stems = StemRenderer.Render(arr, E, N, Rate);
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
        var compositionReceipt = MusicCompositionReceiptSigner.Sign(
            MusicCompositionReceiptSigner.Assemble(motif, arr, stemReceipt, mixPolicy, mixed),
            D, E, N);

        return new Bundle(motif, arr, stems, stemReceipt, mixPolicy, mixed, compositionReceipt);
    }

    [Fact]
    public void FullChain_AllLayersVerify()
    {
        var b = BuildBundle();
        MotifIdentitySigner.Verify(b.Motif, E, N).Should().BeTrue();
        MotifArrangementSigner.Verify(b.Arrangement, E, N).Should().BeTrue();
        StemRenderReceiptSigner.Verify(b.StemReceipt, E, N).Should().BeTrue();
        MixPolicySigner.Verify(b.MixPolicy, E, N).Should().BeTrue();
        MusicCompositionReceiptSigner.Verify(b.CompositionReceipt, E, N).Should().BeTrue();
    }

    [Fact]
    public void Composition_Is_Deterministic_BySeed()
    {
        var a = BuildBundle(seed: 7L);
        var b = BuildBundle(seed: 7L);
        a.CompositionReceipt.ReceiptHashBlake2b.Should().Be(b.CompositionReceipt.ReceiptHashBlake2b);
        a.CompositionReceipt.MixedAudioHashBlake2b.Should().Be(b.CompositionReceipt.MixedAudioHashBlake2b);
    }

    [Fact]
    public void Different_Seeds_Produce_Different_Receipts()
    {
        var a = BuildBundle(seed: 1L);
        var b = BuildBundle(seed: 2L);
        a.CompositionReceipt.ReceiptHashBlake2b.Should().NotBe(b.CompositionReceipt.ReceiptHashBlake2b);
        a.CompositionReceipt.MixedAudioHashBlake2b.Should().NotBe(b.CompositionReceipt.MixedAudioHashBlake2b);
    }

    [Fact]
    public void Tamper_AudioBytes_PostMix_BreaksReassemble()
    {
        var b = BuildBundle();
        var mutated = b.Mixed with { Samples16 = b.Mixed.Samples16.SetItem(0, (short)((b.Mixed.Samples16[0] + 1) & 0xFFFF)) };
        var rTampered = MusicCompositionReceiptSigner.Assemble(b.Motif, b.Arrangement, b.StemReceipt, b.MixPolicy, mutated);
        rTampered.MixedAudioHashBlake2b.Should().NotBe(b.CompositionReceipt.MixedAudioHashBlake2b);
    }

    [Fact]
    public void Tamper_AnyLayer_Breaks_CompositionVerify()
    {
        var b = BuildBundle();
        MusicCompositionReceiptSigner.Verify(
            b.CompositionReceipt with { MotifHashBlake2b = new string('0', 64) }, E, N).Should().BeFalse();
        MusicCompositionReceiptSigner.Verify(
            b.CompositionReceipt with { ArrangementHashBlake2b = new string('0', 64) }, E, N).Should().BeFalse();
        MusicCompositionReceiptSigner.Verify(
            b.CompositionReceipt with { StemRenderReceiptHashBlake2b = new string('0', 64) }, E, N).Should().BeFalse();
        MusicCompositionReceiptSigner.Verify(
            b.CompositionReceipt with { MixPolicyHashBlake2b = new string('0', 64) }, E, N).Should().BeFalse();
        MusicCompositionReceiptSigner.Verify(
            b.CompositionReceipt with { MixedAudioHashBlake2b = new string('0', 64) }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Receipt_Bookkeeping_Matches_RenderedAudio()
    {
        var b = BuildBundle();
        b.CompositionReceipt.SampleRateHz.Should().Be(b.Mixed.SampleRateHz);
        b.CompositionReceipt.SampleCount.Should().Be(b.Mixed.Samples16.Length);
        b.CompositionReceipt.MotifId.Should().Be(b.Motif.MotifId);
    }
}
