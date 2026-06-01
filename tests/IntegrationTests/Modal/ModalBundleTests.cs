// E23 — Multi-Modal Output.

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Modal.V1;
using Xunit;

namespace IntegrationTests.Modal;

[Trait("Phase", "Real-Modal-E23")]
public sealed class ModalBundleTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string Seed = "STORYSEEDABCDEF0123456789";

    private static ModalOutputReceipt OutFor(ModalKind k, string tag, string payload)
        => ModalOutputSigner.Sign(ModalOutputSigner.Assemble(Seed, k, tag, payload), D, E, N);

    private static ImmutableArray<ModalOutputReceipt> AllFour() => ImmutableArray.Create(
        OutFor(ModalKind.Mp4,         "mp4-h264-aac",      "P-MP4"),
        OutFor(ModalKind.ComicStrip,  "comic-strip-grid",  "P-COMIC"),
        OutFor(ModalKind.Podcast,     "podcast-mp3-mono",  "P-POD"),
        OutFor(ModalKind.Novella,     "novella-markdown",  "P-NOV"));

    [Fact]
    public void Bundle_Verifies()
    {
        var b = ModalBundleSigner.Sign(ModalBundleSigner.Assemble(Seed, AllFour()), D, E, N);
        ModalBundleSigner.Verify(b, E, N).Should().BeTrue();
        b.Schema.Should().Be(ModalBundleReceipt.SchemaTag);
        b.Outputs.Length.Should().Be(4);
    }

    [Fact]
    public void Determinism()
    {
        var a = ModalBundleSigner.Sign(ModalBundleSigner.Assemble(Seed, AllFour()), D, E, N);
        var b = ModalBundleSigner.Sign(ModalBundleSigner.Assemble(Seed, AllFour()), D, E, N);
        a.BundleHashBlake2b.Should().Be(b.BundleHashBlake2b);
        a.LineageMerkleHashBlake2b.Should().Be(b.LineageMerkleHashBlake2b);
    }

    [Fact]
    public void All_Outputs_Share_Story_Seed_Lineage()
    {
        var bundle = ModalBundleSigner.Assemble(Seed, AllFour());
        foreach (var o in bundle.Outputs)
            o.StorySeedHashBlake2b.Should().Be(Seed);
    }

    [Fact]
    public void Each_Output_Verifies()
    {
        foreach (var o in AllFour()) ModalOutputSigner.Verify(o, E, N).Should().BeTrue();
    }

    [Fact]
    public void Lineage_Hash_Differs_By_Modality()
    {
        var a = ModalOutputSigner.Assemble(Seed, ModalKind.Mp4, "tag", "P");
        var b = ModalOutputSigner.Assemble(Seed, ModalKind.Novella, "tag", "P");
        a.LineageHashBlake2b.Should().NotBe(b.LineageHashBlake2b);
    }

    [Fact]
    public void Refuses_Mismatched_Seed()
    {
        var alien = ModalOutputSigner.Sign(ModalOutputSigner.Assemble("OTHERSEED", ModalKind.Mp4, "t", "P"), D, E, N);
        Action a = () => ModalBundleSigner.Assemble(Seed, ImmutableArray.Create(alien));
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.modal.bundle|output-seed-hash-mismatch");
    }

    [Fact]
    public void Refuses_Duplicate_Modality()
    {
        var dup = ImmutableArray.Create(
            OutFor(ModalKind.Mp4, "t", "P1"),
            OutFor(ModalKind.Mp4, "t", "P2"));
        Action a = () => ModalBundleSigner.Assemble(Seed, dup);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.modal.bundle|modality-duplicate");
    }

    [Fact]
    public void Refuses_Unsigned_Output()
    {
        var b = AllFour().ToBuilder();
        b[1] = b[1] with { OutputHashBlake2b = "", SignatureHex = "" };
        Action a = () => ModalBundleSigner.Assemble(Seed, b.ToImmutable());
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.modal.bundle|output-unsigned");
    }

    [Fact]
    public void Refuses_Empty_Outputs()
    {
        Action a = () => ModalBundleSigner.Assemble(Seed, ImmutableArray<ModalOutputReceipt>.Empty);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.modal.bundle|outputs-empty");
    }

    [Fact]
    public void Refuses_Empty_Seed_Hash()
    {
        Action a = () => ModalOutputSigner.Assemble("", ModalKind.Mp4, "t", "P");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.modal.output|story-seed-hash-empty");
    }

    [Fact]
    public void Refuses_Empty_Payload_Hash()
    {
        Action a = () => ModalOutputSigner.Assemble(Seed, ModalKind.Mp4, "t", "");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.modal.output|payload-hash-empty");
    }

    [Fact]
    public void Tamper_Output_Breaks_Bundle_Verify()
    {
        var bundle = ModalBundleSigner.Sign(ModalBundleSigner.Assemble(Seed, AllFour()), D, E, N);
        var bld = bundle.Outputs.ToBuilder();
        bld[0] = bld[0] with { PayloadHashBlake2b = "TAMPERED" };
        ModalBundleSigner.Verify(bundle with { Outputs = bld.ToImmutable() }, E, N).Should().BeFalse();
    }
}
