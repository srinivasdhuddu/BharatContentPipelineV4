// E7.M5 — MusicCompositionReceipt + Signer tests (KAN-224).

using System;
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

[Trait("Phase", "Real-M5")]
public sealed class MusicCompositionReceiptTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const int Rate = 8000;

    private sealed record Chain(
        MotifIdentity Motif,
        MotifArrangement Arrangement,
        StemRenderReceipt StemReceipt,
        MixPolicy MixPolicy,
        MixedBuffer Mixed);

    private static Chain BuildChain(long seed = 1L, double master = -3.0)
    {
        var unsignedMotif = new MotifIdentity(
            Schema: MotifIdentity.SchemaTag,
            MotifId: "krishna-flute-v1", Name: "test", Raga: "yaman",
            Tala: "teen-taal", MoodTag: "devotional", IntentTag: "test",
            SourceFamily: "owned-ip.midi.v1",
            NotesCanonical: "Ni|Re|Ga|Ma#|Pa|Dha|Ni|Sa",
            MotifHashBlake2b: "", SignatureHex: "");
        var motif = MotifIdentitySigner.Sign(unsignedMotif, D, E, N);

        var arr = ProceduralOrchestrator.Arrange(motif, E, N, seed, 120, 2, 4);
        var signedArr = MotifArrangementSigner.Sign(arr, D, E, N);

        var stems = StemRenderer.Render(signedArr, E, N, Rate);
        var stemReceiptUnsigned = StemRenderReceiptSigner.Assemble(signedArr, stems);
        var stemReceipt = StemRenderReceiptSigner.Sign(stemReceiptUnsigned, D, E, N);

        var policy = new MixPolicy(
            Schema: MixPolicy.SchemaTag,
            StemGains: ImmutableArray.Create(
                new StemGain(MotifArrangement.StemLead, 0),
                new StemGain(MotifArrangement.StemPad, -3),
                new StemGain(MotifArrangement.StemPerc, -6),
                new StemGain(MotifArrangement.StemBass, -2)),
            MasterGainDb: master,
            PolicyHashBlake2b: "",
            SignatureHex: "");
        var signedPolicy = MixPolicySigner.Sign(policy, D, E, N);

        var mixed = AdaptiveMixer.Mix(stems, signedPolicy, E, N);
        return new Chain(motif, signedArr, stemReceipt, signedPolicy, mixed);
    }

    [Fact]
    public void Assemble_PopulatesAllFiveHashes()
    {
        var c = BuildChain();
        var r = MusicCompositionReceiptSigner.Assemble(c.Motif, c.Arrangement, c.StemReceipt, c.MixPolicy, c.Mixed);
        r.Schema.Should().Be(MusicCompositionReceipt.SchemaTag);
        r.MotifId.Should().Be(c.Motif.MotifId);
        r.MotifHashBlake2b.Should().Be(c.Motif.MotifHashBlake2b);
        r.ArrangementHashBlake2b.Should().Be(c.Arrangement.ArrangementHashBlake2b);
        r.StemRenderReceiptHashBlake2b.Should().Be(c.StemReceipt.ReceiptHashBlake2b);
        r.MixPolicyHashBlake2b.Should().Be(c.MixPolicy.PolicyHashBlake2b);
        r.MixedAudioHashBlake2b.Length.Should().Be(64);
        r.SampleRateHz.Should().Be(Rate);
        r.SampleCount.Should().Be(c.Mixed.Samples16.Length);
    }

    [Fact]
    public void Sign_Verify_Roundtrip()
    {
        var c = BuildChain();
        var r = MusicCompositionReceiptSigner.Assemble(c.Motif, c.Arrangement, c.StemReceipt, c.MixPolicy, c.Mixed);
        var signed = MusicCompositionReceiptSigner.Sign(r, D, E, N);
        signed.ReceiptHashBlake2b.Length.Should().Be(64);
        signed.SignatureHex.Should().NotBeNullOrEmpty();
        MusicCompositionReceiptSigner.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact]
    public void Tamper_MotifHash_Fails()
    {
        var c = BuildChain();
        var r = MusicCompositionReceiptSigner.Assemble(c.Motif, c.Arrangement, c.StemReceipt, c.MixPolicy, c.Mixed);
        var signed = MusicCompositionReceiptSigner.Sign(r, D, E, N);
        MusicCompositionReceiptSigner.Verify(signed with { MotifHashBlake2b = new string('0', 64) }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tamper_ArrangementHash_Fails()
    {
        var c = BuildChain();
        var r = MusicCompositionReceiptSigner.Assemble(c.Motif, c.Arrangement, c.StemReceipt, c.MixPolicy, c.Mixed);
        var signed = MusicCompositionReceiptSigner.Sign(r, D, E, N);
        MusicCompositionReceiptSigner.Verify(signed with { ArrangementHashBlake2b = new string('0', 64) }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tamper_StemReceiptHash_Fails()
    {
        var c = BuildChain();
        var r = MusicCompositionReceiptSigner.Assemble(c.Motif, c.Arrangement, c.StemReceipt, c.MixPolicy, c.Mixed);
        var signed = MusicCompositionReceiptSigner.Sign(r, D, E, N);
        MusicCompositionReceiptSigner.Verify(signed with { StemRenderReceiptHashBlake2b = new string('0', 64) }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tamper_MixPolicyHash_Fails()
    {
        var c = BuildChain();
        var r = MusicCompositionReceiptSigner.Assemble(c.Motif, c.Arrangement, c.StemReceipt, c.MixPolicy, c.Mixed);
        var signed = MusicCompositionReceiptSigner.Sign(r, D, E, N);
        MusicCompositionReceiptSigner.Verify(signed with { MixPolicyHashBlake2b = new string('0', 64) }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tamper_MixedAudioHash_Fails()
    {
        var c = BuildChain();
        var r = MusicCompositionReceiptSigner.Assemble(c.Motif, c.Arrangement, c.StemReceipt, c.MixPolicy, c.Mixed);
        var signed = MusicCompositionReceiptSigner.Sign(r, D, E, N);
        MusicCompositionReceiptSigner.Verify(signed with { MixedAudioHashBlake2b = new string('0', 64) }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tamper_MixedAudioBytes_BeforeAssemble_IsDetected()
    {
        var c = BuildChain();
        // Mutate one mixed sample after build but before assemble.
        var mutated = c.Mixed with { Samples16 = c.Mixed.Samples16.SetItem(0, (short)((c.Mixed.Samples16[0] + 1) & 0xFFFF)) };
        var rOriginal = MusicCompositionReceiptSigner.Assemble(c.Motif, c.Arrangement, c.StemReceipt, c.MixPolicy, c.Mixed);
        var rMutated = MusicCompositionReceiptSigner.Assemble(c.Motif, c.Arrangement, c.StemReceipt, c.MixPolicy, mutated);
        rMutated.MixedAudioHashBlake2b.Should().NotBe(rOriginal.MixedAudioHashBlake2b);
    }

    [Fact]
    public void Assemble_DifferentChains_DifferentReceiptHashes()
    {
        var a = BuildChain(seed: 1L);
        var b = BuildChain(seed: 2L);
        var ra = MusicCompositionReceiptSigner.Sign(
            MusicCompositionReceiptSigner.Assemble(a.Motif, a.Arrangement, a.StemReceipt, a.MixPolicy, a.Mixed), D, E, N);
        var rb = MusicCompositionReceiptSigner.Sign(
            MusicCompositionReceiptSigner.Assemble(b.Motif, b.Arrangement, b.StemReceipt, b.MixPolicy, b.Mixed), D, E, N);
        ra.ReceiptHashBlake2b.Should().NotBe(rb.ReceiptHashBlake2b);
        ra.MixedAudioHashBlake2b.Should().NotBe(rb.MixedAudioHashBlake2b);
    }

    [Fact]
    public void Assemble_UnsignedMotif_Throws()
    {
        var c = BuildChain();
        var unsignedMotif = c.Motif with { MotifHashBlake2b = "" };
        FluentActions.Invoking(() =>
            MusicCompositionReceiptSigner.Assemble(unsignedMotif, c.Arrangement, c.StemReceipt, c.MixPolicy, c.Mixed))
            .Should().Throw<InvalidOperationException>().WithMessage("*motif-unsigned*");
    }

    [Fact]
    public void Assemble_UnsignedArrangement_Throws()
    {
        var c = BuildChain();
        var unsigned = c.Arrangement with { ArrangementHashBlake2b = "" };
        FluentActions.Invoking(() =>
            MusicCompositionReceiptSigner.Assemble(c.Motif, unsigned, c.StemReceipt, c.MixPolicy, c.Mixed))
            .Should().Throw<InvalidOperationException>().WithMessage("*arrangement-unsigned*");
    }

    [Fact]
    public void Assemble_UnsignedStemReceipt_Throws()
    {
        var c = BuildChain();
        var unsigned = c.StemReceipt with { ReceiptHashBlake2b = "" };
        FluentActions.Invoking(() =>
            MusicCompositionReceiptSigner.Assemble(c.Motif, c.Arrangement, unsigned, c.MixPolicy, c.Mixed))
            .Should().Throw<InvalidOperationException>().WithMessage("*stem-receipt-unsigned*");
    }

    [Fact]
    public void Assemble_UnsignedMixPolicy_Throws()
    {
        var c = BuildChain();
        var unsigned = c.MixPolicy with { PolicyHashBlake2b = "" };
        FluentActions.Invoking(() =>
            MusicCompositionReceiptSigner.Assemble(c.Motif, c.Arrangement, c.StemReceipt, unsigned, c.Mixed))
            .Should().Throw<InvalidOperationException>().WithMessage("*mix-policy-unsigned*");
    }

    [Fact]
    public void Assemble_NullArgs_Throw()
    {
        var c = BuildChain();
        FluentActions.Invoking(() => MusicCompositionReceiptSigner.Assemble(null!, c.Arrangement, c.StemReceipt, c.MixPolicy, c.Mixed))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => MusicCompositionReceiptSigner.Assemble(c.Motif, null!, c.StemReceipt, c.MixPolicy, c.Mixed))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => MusicCompositionReceiptSigner.Assemble(c.Motif, c.Arrangement, null!, c.MixPolicy, c.Mixed))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => MusicCompositionReceiptSigner.Assemble(c.Motif, c.Arrangement, c.StemReceipt, null!, c.Mixed))
            .Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => MusicCompositionReceiptSigner.Assemble(c.Motif, c.Arrangement, c.StemReceipt, c.MixPolicy, null!))
            .Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Sign_NullArg_Throws()
    {
        FluentActions.Invoking(() => MusicCompositionReceiptSigner.Sign(null!, D, E, N))
            .Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Verify_NullArg_Throws()
    {
        FluentActions.Invoking(() => MusicCompositionReceiptSigner.Verify(null!, E, N))
            .Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Full_Chain_Integration_VerifiesEveryLayer()
    {
        var c = BuildChain();
        MotifIdentitySigner.Verify(c.Motif, E, N).Should().BeTrue();
        MotifArrangementSigner.Verify(c.Arrangement, E, N).Should().BeTrue();
        StemRenderReceiptSigner.Verify(c.StemReceipt, E, N).Should().BeTrue();
        MixPolicySigner.Verify(c.MixPolicy, E, N).Should().BeTrue();
        var r = MusicCompositionReceiptSigner.Sign(
            MusicCompositionReceiptSigner.Assemble(c.Motif, c.Arrangement, c.StemReceipt, c.MixPolicy, c.Mixed), D, E, N);
        MusicCompositionReceiptSigner.Verify(r, E, N).Should().BeTrue();
    }

    [Fact]
    public void Reason_Helper_PrefixesNs()
    {
        MusicCompositionReceiptSigner.Reason("ok").Should().Be("cinema.music.real.receipt.sign|ok");
    }
}
