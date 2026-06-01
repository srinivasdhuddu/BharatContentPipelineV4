// E6.A4a — Asset ingest pipeline tests (KAN-216).

using System;
using System.IO;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Assets.V2;
using SharedLibrary.Intelligence.Assets.V2.Dedup;
using SharedLibrary.Intelligence.Assets.V2.Ingest;
using SharedLibrary.Intelligence.Assets.V2.Ledger;
using Xunit;

namespace IntegrationTests.AssetLibrary;

[Trait("Phase", "Real-A4a")]
public class AssetIngestPipelineTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static string WriteTempBytes(byte[] bytes)
    {
        var path = Path.Combine(Path.GetTempPath(), $"asset-ingest-{Guid.NewGuid():N}.bin");
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private static void Cleanup(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
        try { if (File.Exists(path + AssetIngestPipeline.SidecarSuffix)) File.Delete(path + AssetIngestPipeline.SidecarSuffix); } catch { }
    }

    [Fact]
    public void Ingest_Computes_Sha_And_Writes_Sidecar()
    {
        var path = WriteTempBytes(new byte[] { 1, 2, 3, 4 });
        try
        {
            var receipt = AssetIngestPipeline.Ingest(
                path, AssetKind3D.Texture, "https://polyhaven.com/asset/test_tex",
                "CC0-1.0", D, E, N);

            receipt.Schema.Should().Be(AssetImportReceipt.SchemaTag);
            receipt.FilePath.Should().Be(path);
            receipt.SidecarPath.Should().Be(path + AssetIngestPipeline.SidecarSuffix);
            receipt.LedgerEntry.ContentSha256Hex.Should().Be(AssetContentHash.ComputeSha256Hex(path));
            receipt.LedgerEntry.SizeBytes.Should().Be(4L);
            receipt.LedgerEntry.LicenseTag.Should().Be("CC0-1.0");
            receipt.LedgerEntry.DedupKey.Should().StartWith("texture|");
            File.Exists(receipt.SidecarPath).Should().BeTrue();
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public void Ingest_Signs_LedgerEntry_VerifiesUnderCharterTriple()
    {
        var path = WriteTempBytes(new byte[] { 7, 7, 7, 7 });
        try
        {
            var receipt = AssetIngestPipeline.Ingest(
                path, AssetKind3D.Rig, "https://example.org/rig", "CC0-1.0", D, E, N);

            AssetLedgerSigner.Verify(receipt.LedgerEntry, E, N).Should().BeTrue();
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public void Ingest_RoundTrip_Write_Read_Verify()
    {
        var path = WriteTempBytes(new byte[] { 0xAB, 0xCD });
        try
        {
            AssetIngestPipeline.Ingest(path, AssetKind3D.Prop, "src://x", "CC0-1.0", D, E, N);
            var read = AssetIngestPipeline.ReadSidecar(path);
            read.LedgerEntry.ContentSha256Hex.Should().Be(AssetContentHash.ComputeSha256Hex(path));
            AssetIngestPipeline.Verify(path, E, N).Should().BeTrue();
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public void Ingest_SameBytes_Twice_ProducesSameSignedEntry()
    {
        var pathA = WriteTempBytes(new byte[] { 9, 9, 9 });
        var pathB = WriteTempBytes(new byte[] { 9, 9, 9 });
        try
        {
            var a = AssetIngestPipeline.Ingest(pathA, AssetKind3D.Material, "src://x", "CC0-1.0", D, E, N);
            var b = AssetIngestPipeline.Ingest(pathB, AssetKind3D.Material, "src://x", "CC0-1.0", D, E, N);
            a.LedgerEntry.DedupKey.Should().Be(b.LedgerEntry.DedupKey);
            a.LedgerEntry.ContentSha256Hex.Should().Be(b.LedgerEntry.ContentSha256Hex);
            a.LedgerEntry.ContentHashBlake2b.Should().Be(b.LedgerEntry.ContentHashBlake2b);
            a.LedgerEntry.SignatureHex.Should().Be(b.LedgerEntry.SignatureHex);
        }
        finally { Cleanup(pathA); Cleanup(pathB); }
    }

    [Fact]
    public void Verify_ReturnsFalse_When_BytesTampered()
    {
        var path = WriteTempBytes(new byte[] { 0x10, 0x20, 0x30 });
        try
        {
            AssetIngestPipeline.Ingest(path, AssetKind3D.Decal, "src://x", "CC0-1.0", D, E, N);
            // Flip a byte.
            var raw = File.ReadAllBytes(path);
            raw[0] ^= 0xFF;
            File.WriteAllBytes(path, raw);

            AssetIngestPipeline.Verify(path, E, N).Should().BeFalse();
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public void Verify_ReturnsFalse_When_SidecarMissing()
    {
        var path = WriteTempBytes(new byte[] { 1 });
        try
        {
            // No sidecar written.
            AssetIngestPipeline.Verify(path, E, N).Should().BeFalse();
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public void Verify_ReturnsFalse_When_SidecarJsonTampered()
    {
        var path = WriteTempBytes(new byte[] { 5, 6, 7 });
        try
        {
            AssetIngestPipeline.Ingest(path, AssetKind3D.Lut, "src://x", "CC0-1.0", D, E, N);
            // Tamper the sidecar JSON — flip "CC0-1.0" to "CC0-1.1".
            var sidecar = path + AssetIngestPipeline.SidecarSuffix;
            var text = File.ReadAllText(sidecar);
            text = text.Replace("CC0-1.0", "CC0-1.1");
            File.WriteAllText(sidecar, text);

            AssetIngestPipeline.Verify(path, E, N).Should().BeFalse();
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public void WriteSidecar_RefusesUnsigned()
    {
        var unsigned = new AssetLedgerEntry(
            AssetLedgerEntry.SchemaTag, "rig|" + new string('A', 64),
            AssetKind3D.Rig, new string('A', 64), "src://x", "CC0-1.0", 1L,
            "", "", "test");
        var receipt = new AssetImportReceipt(
            AssetImportReceipt.SchemaTag,
            Path.GetTempFileName(), Path.GetTempFileName() + ".ingest.json",
            unsigned, "test");
        try
        {
            FluentActions.Invoking(() => AssetIngestPipeline.WriteSidecar(receipt))
                .Should().Throw<InvalidOperationException>()
                .WithMessage("*cannot-write-unsigned*");
        }
        finally
        {
            Cleanup(receipt.FilePath);
        }
    }

    [Fact]
    public void WriteSidecar_RefusesOverwriteByDefault()
    {
        var path = WriteTempBytes(new byte[] { 1 });
        try
        {
            AssetIngestPipeline.Ingest(path, AssetKind3D.Vfx, "src://x", "CC0-1.0", D, E, N);
            FluentActions.Invoking(() =>
                    AssetIngestPipeline.Ingest(path, AssetKind3D.Vfx, "src://x", "CC0-1.0", D, E, N))
                .Should().Throw<IOException>()
                .WithMessage("*sidecar-exists*");
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public void WriteSidecar_AllowsOverwriteWithFlag()
    {
        var path = WriteTempBytes(new byte[] { 1 });
        try
        {
            AssetIngestPipeline.Ingest(path, AssetKind3D.Vfx, "src://x", "CC0-1.0", D, E, N);
            FluentActions.Invoking(() =>
                    AssetIngestPipeline.Ingest(path, AssetKind3D.Vfx, "src://x", "CC0-1.0", D, E, N, overwriteSidecar: true))
                .Should().NotThrow();
        }
        finally { Cleanup(path); }
    }

    [Fact]
    public void Ingest_MissingFile_Throws()
    {
        var bogus = Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.bin");
        FluentActions.Invoking(() =>
                AssetIngestPipeline.Ingest(bogus, AssetKind3D.Rig, "src://x", "CC0-1.0", D, E, N))
            .Should().Throw<FileNotFoundException>();
    }

    [Fact]
    public void Ingest_NullArgs_Throw()
    {
        FluentActions.Invoking(() =>
            AssetIngestPipeline.Ingest(null!, AssetKind3D.Rig, "src://x", "CC0-1.0", D, E, N))
            .Should().Throw<ArgumentException>();

        var p = WriteTempBytes(new byte[] { 1 });
        try
        {
            FluentActions.Invoking(() =>
                AssetIngestPipeline.Ingest(p, AssetKind3D.Rig, null!, "CC0-1.0", D, E, N))
                .Should().Throw<ArgumentException>();
            FluentActions.Invoking(() =>
                AssetIngestPipeline.Ingest(p, AssetKind3D.Rig, "src://x", null!, D, E, N))
                .Should().Throw<ArgumentException>();
        }
        finally { Cleanup(p); }
    }

    [Fact]
    public void SidecarPath_HasIngestJsonSuffix()
    {
        AssetIngestPipeline.SidecarPath("/tmp/a.bin").Should().Be("/tmp/a.bin.ingest.json");
    }
}
