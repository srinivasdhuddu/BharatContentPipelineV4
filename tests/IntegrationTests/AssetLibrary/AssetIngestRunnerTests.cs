// E6.A4b — Asset ingest runner tests (KAN-217).

using System;
using System.Collections.Immutable;
using System.IO;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Assets.V2;
using SharedLibrary.Intelligence.Assets.V2.Ingest;
using SharedLibrary.Intelligence.Assets.V2.Ledger;
using Xunit;

namespace IntegrationTests.AssetLibrary;

[Trait("Phase", "Real-A4b")]
public class AssetIngestRunnerTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static string WriteTempBytes(byte[] bytes)
    {
        var p = Path.Combine(Path.GetTempPath(), $"runner-{Guid.NewGuid():N}.bin");
        File.WriteAllBytes(p, bytes);
        return p;
    }

    private static void Cleanup(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
        try { if (File.Exists(path + AssetIngestPipeline.SidecarSuffix)) File.Delete(path + AssetIngestPipeline.SidecarSuffix); } catch { }
    }

    [Fact]
    public void Run_ProducesReceipts_AllVerify()
    {
        var p1 = WriteTempBytes(new byte[] { 1, 2 });
        var p2 = WriteTempBytes(new byte[] { 3, 4 });
        try
        {
            var rows = ImmutableArray.Create(
                new AssetIngestManifestRow(p1, AssetKind3D.Texture, "https://polyhaven.com/a/x", "CC0-1.0"),
                new AssetIngestManifestRow(p2, AssetKind3D.EnvHdri, "https://polyhaven.com/a/y", "CC0-1.0"));
            var manifest = new AssetIngestManifest(
                AssetIngestManifest.SchemaTag, AssetLicenseAllowlist.SourcePolyHaven, rows);

            var receipts = AssetIngestRunner.Run(manifest, D, E, N);

            receipts.Length.Should().Be(2);
            foreach (var r in receipts)
            {
                AssetLedgerSigner.Verify(r.LedgerEntry, E, N).Should().BeTrue();
            }
        }
        finally { Cleanup(p1); Cleanup(p2); }
    }

    [Fact]
    public void Run_RejectsNonAllowlistedLicense()
    {
        var p = WriteTempBytes(new byte[] { 1 });
        try
        {
            var rows = ImmutableArray.Create(
                new AssetIngestManifestRow(p, AssetKind3D.Prop, "https://x", "ARR-2026"));
            var manifest = new AssetIngestManifest(
                AssetIngestManifest.SchemaTag, AssetLicenseAllowlist.SourceOpenGameArt, rows);

            FluentActions.Invoking(() => AssetIngestRunner.Run(manifest, D, E, N))
                .Should().Throw<InvalidOperationException>()
                .WithMessage("*license-not-allowed*ARR-2026*");
        }
        finally { Cleanup(p); }
    }

    [Fact]
    public void Run_RejectsUnknownSource()
    {
        var p = WriteTempBytes(new byte[] { 1 });
        try
        {
            var rows = ImmutableArray.Create(
                new AssetIngestManifestRow(p, AssetKind3D.Prop, "https://x", "CC0-1.0"));
            var manifest = new AssetIngestManifest(
                AssetIngestManifest.SchemaTag, "rogue-source", rows);

            FluentActions.Invoking(() => AssetIngestRunner.Run(manifest, D, E, N))
                .Should().Throw<InvalidOperationException>()
                .WithMessage("*unknown-source*");
        }
        finally { Cleanup(p); }
    }

    [Fact]
    public void Run_RejectsEmptyRows()
    {
        var manifest = new AssetIngestManifest(
            AssetIngestManifest.SchemaTag,
            AssetLicenseAllowlist.SourceKenney,
            ImmutableArray<AssetIngestManifestRow>.Empty);
        FluentActions.Invoking(() => AssetIngestRunner.Run(manifest, D, E, N))
            .Should().Throw<ArgumentException>()
            .WithMessage("*manifest-empty*");
    }

    [Fact]
    public void Run_RejectsDefaultRows()
    {
        var manifest = new AssetIngestManifest(
            AssetIngestManifest.SchemaTag,
            AssetLicenseAllowlist.SourceKenney,
            default);
        FluentActions.Invoking(() => AssetIngestRunner.Run(manifest, D, E, N))
            .Should().Throw<ArgumentException>()
            .WithMessage("*manifest-empty*");
    }

    [Fact]
    public void Run_NullManifest_Throws()
    {
        FluentActions.Invoking(() => AssetIngestRunner.Run(null!, D, E, N))
            .Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Run_EmptySource_Throws()
    {
        var manifest = new AssetIngestManifest(
            AssetIngestManifest.SchemaTag, "",
            ImmutableArray.Create(
                new AssetIngestManifestRow("x", AssetKind3D.Prop, "y", "CC0-1.0")));
        FluentActions.Invoking(() => AssetIngestRunner.Run(manifest, D, E, N))
            .Should().Throw<ArgumentException>()
            .WithMessage("*manifest-source-required*");
    }

    [Fact]
    public void Reason_Helper_PrefixesNs()
    {
        AssetIngestRunner.Reason("ok").Should().Be("cinema.assets.real.ingest.runner|ok");
    }
}
