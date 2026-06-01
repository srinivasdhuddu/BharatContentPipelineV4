// E7.M3 — StemRenderer + StemRenderReceiptSigner tests (KAN-222).

using System;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Music.V1.Motif;
using SharedLibrary.Intelligence.Music.V1.Orchestrator;
using SharedLibrary.Intelligence.Music.V1.Stem;
using Xunit;

namespace IntegrationTests.Music;

[Trait("Phase", "Real-M3")]
public sealed class StemRendererTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const int Rate = 8000;

    private static MotifArrangement SignedArr(long seed = 1L, int tempo = 120, int bars = 2, int beats = 4)
    {
        var unsignedMotif = new MotifIdentity(
            Schema: MotifIdentity.SchemaTag,
            MotifId: "krishna-flute-v1",
            Name: "test",
            Raga: "yaman",
            Tala: "teen-taal",
            MoodTag: "devotional",
            IntentTag: "test",
            SourceFamily: "owned-ip.midi.v1",
            NotesCanonical: "Ni|Re|Ga|Ma#|Pa|Dha|Ni|Sa",
            MotifHashBlake2b: "",
            SignatureHex: "");
        var motif = MotifIdentitySigner.Sign(unsignedMotif, D, E, N);
        var arr = ProceduralOrchestrator.Arrange(motif, E, N, seed, tempo, bars, beats);
        return MotifArrangementSigner.Sign(arr, D, E, N);
    }

    [Fact]
    public void Render_ProducesAllFourStems()
    {
        var buffers = StemRenderer.Render(SignedArr(), E, N, Rate);
        buffers.Length.Should().Be(4);
        buffers.Select(b => b.StemTag).Should().Equal(
            MotifArrangement.StemLead,
            MotifArrangement.StemPad,
            MotifArrangement.StemPerc,
            MotifArrangement.StemBass);
        buffers.All(b => b.SampleRateHz == Rate).Should().BeTrue();
        buffers.All(b => b.Channels == 1).Should().BeTrue();
    }

    [Fact]
    public void Render_IsDeterministic()
    {
        var a = StemRenderer.Render(SignedArr(seed: 7L), E, N, Rate);
        var b = StemRenderer.Render(SignedArr(seed: 7L), E, N, Rate);
        for (int i = 0; i < a.Length; i++)
        {
            a[i].Samples16.SequenceEqual(b[i].Samples16).Should().BeTrue();
        }
    }

    [Fact]
    public void Render_AllBuffers_SameLength()
    {
        var buffers = StemRenderer.Render(SignedArr(), E, N, Rate);
        int len = buffers[0].Samples16.Length;
        buffers.All(b => b.Samples16.Length == len).Should().BeTrue();
    }

    [Fact]
    public void Render_NonEmpty_Audio_OnAtLeastOneStem()
    {
        var buffers = StemRenderer.Render(SignedArr(), E, N, Rate);
        buffers.Any(b => b.Samples16.Any(s => s != 0)).Should().BeTrue();
    }

    [Fact]
    public void Render_PerSeed_DifferentStemMix()
    {
        var a = StemRenderer.Render(SignedArr(seed: 1L), E, N, Rate);
        var b = StemRenderer.Render(SignedArr(seed: 2L), E, N, Rate);
        // At least one stem differs in samples
        bool differs = false;
        for (int i = 0; i < a.Length; i++)
        {
            if (!a[i].Samples16.SequenceEqual(b[i].Samples16)) { differs = true; break; }
        }
        differs.Should().BeTrue();
    }

    [Fact]
    public void Render_UnsignedArrangement_Throws()
    {
        var arr = SignedArr() with { SignatureHex = "" };
        FluentActions.Invoking(() => StemRenderer.Render(arr, E, N, Rate))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*refuse-unsigned-arrangement*");
    }

    [Fact]
    public void Render_TamperedArrangement_Throws()
    {
        var arr = SignedArr() with { TempoBpm = 200 };
        FluentActions.Invoking(() => StemRenderer.Render(arr, E, N, Rate))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*refuse-tampered-arrangement*");
    }

    [Fact]
    public void Render_NullArrangement_Throws()
    {
        FluentActions.Invoking(() => StemRenderer.Render(null!, E, N, Rate))
            .Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Render_BadSampleRate_Throws()
    {
        FluentActions.Invoking(() => StemRenderer.Render(SignedArr(), E, N, 0))
            .Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Render_Samples_InRange()
    {
        var buffers = StemRenderer.Render(SignedArr(), E, N, Rate);
        foreach (var b in buffers)
        {
            foreach (var s in b.Samples16)
            {
                (s >= short.MinValue && s <= short.MaxValue).Should().BeTrue();
            }
        }
    }

    [Fact]
    public void Assemble_PopulatesPerStem_HashAndCount()
    {
        var arr = SignedArr();
        var buffers = StemRenderer.Render(arr, E, N, Rate);
        var receipt = StemRenderReceiptSigner.Assemble(arr, buffers);
        receipt.Stems.Length.Should().Be(4);
        receipt.MotifId.Should().Be(arr.MotifId);
        receipt.ArrangementHashBlake2b.Should().Be(arr.ArrangementHashBlake2b);
        receipt.SampleRateHz.Should().Be(Rate);
        receipt.Stems.All(s => s.StemHashBlake2b.Length == 64).Should().BeTrue();
        receipt.Stems.All(s => s.SampleCount == buffers[0].Samples16.Length).Should().BeTrue();
    }

    [Fact]
    public void Receipt_SignVerify_Roundtrip()
    {
        var arr = SignedArr();
        var buffers = StemRenderer.Render(arr, E, N, Rate);
        var r = StemRenderReceiptSigner.Assemble(arr, buffers);
        var signed = StemRenderReceiptSigner.Sign(r, D, E, N);
        signed.ReceiptHashBlake2b.Length.Should().Be(64);
        signed.SignatureHex.Should().NotBeNullOrEmpty();
        StemRenderReceiptSigner.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact]
    public void Receipt_Tamper_StemHash_Fails()
    {
        var arr = SignedArr();
        var buffers = StemRenderer.Render(arr, E, N, Rate);
        var r = StemRenderReceiptSigner.Assemble(arr, buffers);
        var signed = StemRenderReceiptSigner.Sign(r, D, E, N);

        var mutatedStems = signed.Stems.SetItem(
            0, signed.Stems[0] with { StemHashBlake2b = new string('0', 64) });
        var tampered = signed with { Stems = mutatedStems };
        StemRenderReceiptSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Receipt_Tamper_MotifId_Fails()
    {
        var arr = SignedArr();
        var buffers = StemRenderer.Render(arr, E, N, Rate);
        var r = StemRenderReceiptSigner.Assemble(arr, buffers);
        var signed = StemRenderReceiptSigner.Sign(r, D, E, N);
        StemRenderReceiptSigner.Verify(signed with { MotifId = "other" }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Receipt_NullArg_Throws()
    {
        FluentActions.Invoking(() => StemRenderReceiptSigner.Sign(null!, D, E, N))
            .Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Reason_Helpers_PrefixNs()
    {
        StemRenderer.Reason("ok").Should().Be("cinema.music.real.stem|ok");
        StemRenderReceiptSigner.Reason("ok").Should().Be("cinema.music.real.stem.sign|ok");
    }
}
