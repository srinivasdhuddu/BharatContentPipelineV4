// AL2 gate suite â€” FS scanner determinism + Tier-C migration planner.
//
// Covers:
//   â€¢ FsLedgerScanner.Scan() builds correct entries from a temp tree.
//   â€¢ Two scans of the same tree produce byte-identical canonical JSON.
//   â€¢ Mutation (add file, change byte) breaks the byte-equality (sentinel).
//   â€¢ Misplaced files surface in Skipped, never silently dropped.
//   â€¢ TierCMigrationPlanner.ParseLegacyLedgerMarkdown reads the docs ledger.
//   â€¢ Planner skips bootstrap-required entries with reason.
//   â€¢ Planner targets the correct kind folder (rigâ†’rig, hdriâ†’env_hdri).
//   â€¢ Planner targets the correct family path for the selected bcp47.
//   â€¢ Planner refuses unknown bcp47 override.
//
// Run filter:
//   dotnet test --filter "FullyQualifiedName~AssetLibraryV2Scanning"

using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using SharedLibrary.Intelligence.Assets.V2;
using SharedLibrary.Intelligence.Assets.V2.Scanning;
using Xunit;

namespace IntegrationTests.AssetLibrary;

public class AssetLibraryV2ScanningTests : IDisposable
{
    private readonly string _root;
    private static readonly DateTime FixedUtc = new(2026, 5, 4, 12, 0, 0, DateTimeKind.Utc);

    public AssetLibraryV2ScanningTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "bcpv3_al2_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try { if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true); }
        catch { /* best-effort cleanup */ }
    }

    private string SeedFile(AssetKind3D kind, string bcp47, string name, int rev, string fileName, byte[] bytes)
    {
        var abs = AssetPathContract.BuildCanonicalPath(_root, kind, bcp47, name, rev, fileName);
        Directory.CreateDirectory(Path.GetDirectoryName(abs)!);
        File.WriteAllBytes(abs, bytes);
        return abs;
    }

    // â”€â”€â”€ Scanner â€” basic shape + correctness â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    [Fact]
    public void Scan_EmptyRoot_EmitsZeroEntries()
    {
        var (l, skipped) = FsLedgerScanner.Scan(_root, FixedUtc);
        l.LedgerVersion.Should().Be(1);
        l.EntryCount.Should().Be(0);
        l.Entries.Should().BeEmpty();
        skipped.Should().BeEmpty();
    }

    [Fact]
    public void Scan_PicksUpSeededFile_WithCorrectShaAndSize()
    {
        var bytes = Encoding.UTF8.GetBytes("hello-krishna");
        SeedFile(AssetKind3D.Rig, "hi-IN", "krishna", 1, "krishna.blend", bytes);

        var (l, skipped) = FsLedgerScanner.Scan(_root, FixedUtc);
        skipped.Should().BeEmpty();
        l.Entries.Should().HaveCount(1);
        var e = l.Entries[0];
        e.Kind.Should().Be(AssetKind3D.Rig);
        e.Bcp47.Should().Be("hi-IN");
        e.Name.Should().Be("krishna");
        e.Revision.Should().Be(1);
        e.SizeBytes.Should().Be(bytes.LongLength);
        e.Sha256.Should().Be(Sha256Hex(bytes));
        e.RelativePath.Should().Contain("/").And.NotContain("\\");
    }

    [Fact]
    public void Scan_IgnoresRegistryFolder()
    {
        Directory.CreateDirectory(Path.Combine(_root, FsLedgerScanner.RegistryFolderName));
        File.WriteAllText(Path.Combine(_root, FsLedgerScanner.RegistryFolderName, "ledger.json"), "{}");
        SeedFile(AssetKind3D.Rig, "hi-IN", "krishna", 1, "krishna.blend", new byte[] { 1, 2, 3 });

        var (l, _) = FsLedgerScanner.Scan(_root, FixedUtc);
        l.Entries.Should().HaveCount(1);
        l.Entries.Should().NotContain(e => e.RelativePath.StartsWith("_registry/"));
    }

    [Fact]
    public void Scan_IgnoresMetaJsonSidecars()
    {
        var bin = SeedFile(AssetKind3D.EnvHdri, "en-US", "studio", 1, "studio.hdr", new byte[] { 9, 9 });
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(bin)!, "meta.json"), "{}");

        var (l, _) = FsLedgerScanner.Scan(_root, FixedUtc);
        l.Entries.Should().HaveCount(1);
        l.Entries[0].FileName.Should().Be("studio.hdr");
    }

    [Fact]
    public void Scan_MisplacedFile_SurfacedInSkipped()
    {
        var bad = Path.Combine(_root, "rig", "loose_file.blend");
        Directory.CreateDirectory(Path.GetDirectoryName(bad)!);
        File.WriteAllBytes(bad, new byte[] { 1 });

        var (l, skipped) = FsLedgerScanner.Scan(_root, FixedUtc);
        l.Entries.Should().BeEmpty();
        skipped.Should().HaveCount(1);
        skipped[0].AbsolutePath.Should().Be(bad);
        skipped[0].Reason.Should().Contain("asset.fs.scanner");
    }

    // â”€â”€â”€ Determinism â€” byte-identical canonical JSON across runs â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€

    [Fact]
    public void Scan_TwoRuns_SameTree_ProduceByteIdenticalJson()
    {
        SeedFile(AssetKind3D.Rig,     "hi-IN", "krishna",      1, "krishna.blend",  new byte[] { 1, 2, 3 });
        SeedFile(AssetKind3D.Rig,     "te-IN", "warrior",      2, "warrior.blend",  new byte[] { 4, 5, 6 });
        SeedFile(AssetKind3D.EnvHdri, "en-US", "kuru_dawn",    1, "env.hdr",        new byte[] { 7, 8, 9 });
        SeedFile(AssetKind3D.Material,"hi-IN", "saffron_silk", 1, "mat.blend",      new byte[] { 10, 11 });

        var (l1, _) = FsLedgerScanner.Scan(_root, FixedUtc);
        var (l2, _) = FsLedgerScanner.Scan(_root, FixedUtc);

        var b1 = FsLedgerScanner.ToCanonicalJson(l1);
        var b2 = FsLedgerScanner.ToCanonicalJson(l2);
        b1.Should().BeEquivalentTo(b2);
    }

    [Fact]
    public void Scan_DeterministicOrdering_ByKindThenName()
    {
        // Seed in arbitrary order; expect sorted output.
        SeedFile(AssetKind3D.EnvHdri, "en-US", "zzz_last",  1, "z.hdr",  new byte[] { 1 });
        SeedFile(AssetKind3D.Rig,     "hi-IN", "aaa_first", 1, "a.blend",new byte[] { 2 });
        SeedFile(AssetKind3D.Rig,     "hi-IN", "mmm_mid",   1, "m.blend",new byte[] { 3 });

        var (l, _) = FsLedgerScanner.Scan(_root, FixedUtc);
        l.Entries.Select(e => e.Name).Should().Equal("aaa_first", "mmm_mid", "zzz_last");
        // Rig (=0) should come before EnvHdri (=1).
        l.Entries[0].Kind.Should().Be(AssetKind3D.Rig);
        l.Entries[2].Kind.Should().Be(AssetKind3D.EnvHdri);
    }

    [Fact]
    public void Scan_MutatedByte_BreaksByteEquality_Sentinel()
    {
        var abs = SeedFile(AssetKind3D.Rig, "hi-IN", "krishna", 1, "krishna.blend", new byte[] { 1, 2, 3 });
        var (l1, _) = FsLedgerScanner.Scan(_root, FixedUtc);
        var b1 = FsLedgerScanner.ToCanonicalJson(l1);

        File.WriteAllBytes(abs, new byte[] { 9, 9, 9 });          // change content
        var (l2, _) = FsLedgerScanner.Scan(_root, FixedUtc);
        var b2 = FsLedgerScanner.ToCanonicalJson(l2);

        b1.Should().NotBeEquivalentTo(b2);
        l2.Entries[0].Sha256.Should().NotBe(l1.Entries[0].Sha256);
    }

    [Fact]
    public void ToCanonicalJson_UsesLfLineEndings()
    {
        SeedFile(AssetKind3D.Rig, "hi-IN", "krishna", 1, "krishna.blend", new byte[] { 1 });
        var (l, _) = FsLedgerScanner.Scan(_root, FixedUtc);
        var bytes = FsLedgerScanner.ToCanonicalJson(l);
        var text = Encoding.UTF8.GetString(bytes);
        text.Should().NotContain("\r\n");
        text.Should().Contain("\n");
    }

    [Fact]
    public void Scan_RootMissing_Throws()
    {
        Action act = () => FsLedgerScanner.Scan(Path.Combine(_root, "nope"), FixedUtc);
        act.Should().Throw<DirectoryNotFoundException>();
    }


    // P-CLEAN S8: Tier-C migration planner tests removed alongside
    // their producer (TierCMigrationPlanner.cs moved to
    // DustForTheCinemaOS/MatrixTangle/). FsLedgerScanner suite above is
    // the universal half and remains in src/.

    private static string Sha256Hex(byte[] bytes)
    {
        using var sha = SHA256.Create();
        return Convert.ToHexString(sha.ComputeHash(bytes)).ToLowerInvariant();
    }
}

