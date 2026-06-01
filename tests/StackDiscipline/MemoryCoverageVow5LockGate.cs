// Bharat Cinema OS · Tier 2.13 · MemoryCoverageVow5LockGate.
//
// Vow-5 enforcement. Pins the brother-memory required-file manifest
// against disk reality. Walks up from AppContext.BaseDirectory to
// locate the repo root.
//
// 12 facts. 3 ungated structural pins + 9 env-gated under
// RUN_BROTHER_MEMORY_VOW5_LOCK=1.

namespace StackDiscipline.BrotherMemoryVow5Lock;

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.BrotherMemoryVow.V1;
using Xunit;

public sealed class MemoryCoverageVow5LockGate
{
    public const string Ns      = "cinema.brother.memory.lock";
    public const string EnvFlag = "RUN_BROTHER_MEMORY_VOW5_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 10 && dir is not null; i++)
        {
            if (File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new InvalidOperationException("repo-root-not-found");
    }

    // ── Ungated structural pins ─────────────────

    [Fact]
    public void G_BMV_1_schema_tags_pinned()
    {
        MemoryCoverageReceipt.SchemaTag.Should().Be("cinema.brother.memory.receipt.v1", Reason("receipt-schema-drift"));
        MemoryCoverageEntry.SchemaTag  .Should().Be("cinema.brother.memory.entry.v1",   Reason("entry-schema-drift"));
    }

    [Fact]
    public void G_BMV_2_locked_counts_pinned()
    {
        MemoryCoverageReceipt.LockedMandatoryCount.Should().Be(7, Reason("mandatory-count-drift"));
        MemoryCoverageReceipt.LockedRequiredCount .Should().Be(7, Reason("required-count-drift"));
    }

    [Fact]
    public void G_BMV_3_signer_ns_and_manifest_size()
    {
        MemoryCoverageSigner.Ns.Should().Be("cinema.brother.memory", Reason("ns-drift"));
        MemoryCoverageSigner.RequiredManifest.Count.Should().Be(7, Reason("manifest-size-drift"));
        MemoryCoverageSigner.RequiredManifest.All(x => x.Mandatory).Should().BeTrue(Reason("non-mandatory-snuck-in"));
    }

    // ── Env-gated facts ─────────────────────────

    [Fact]
    public void G_BMV_4_repo_root_resolves()
    {
        if (!Active) return;
        var root = RepoRoot();
        Directory.Exists(root).Should().BeTrue(Reason("repo-root-missing"));
    }

    [Fact]
    public void G_BMV_5_all_manifest_files_exist_on_disk()
    {
        if (!Active) return;
        var root = RepoRoot();
        foreach (var (rel, _) in MemoryCoverageSigner.RequiredManifest)
        {
            var abs = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
            File.Exists(abs).Should().BeTrue(Reason($"missing|{rel}"));
            new FileInfo(abs).Length.Should().BeGreaterThan(0, Reason($"empty|{rel}"));
        }
    }

    [Fact]
    public void G_BMV_6_mint_succeeds_and_counts_correct()
    {
        if (!Active) return;
        var r = MemoryCoverageSigner.Mint(RepoRoot(), D, E, N);
        r.Entries.Count.Should().Be(7, Reason("entries-count-drift"));
        r.MandatoryCount.Should().Be(7, Reason("mandatory-count-drift"));
        r.MandatoryPresentCount.Should().Be(7, Reason("mandatory-present-drift"));
        r.PresentCount.Should().Be(7, Reason("present-count-drift"));
    }

    [Fact]
    public void G_BMV_7_mint_then_verify_succeeds()
    {
        if (!Active) return;
        var r = MemoryCoverageSigner.Mint(RepoRoot(), D, E, N);
        MemoryCoverageSigner.Verify(r, E, N).Should().BeTrue(Reason("verify-rejected-fresh-mint"));
    }

    [Fact]
    public void G_BMV_8_every_entry_has_nonempty_hash()
    {
        if (!Active) return;
        var r = MemoryCoverageSigner.Mint(RepoRoot(), D, E, N);
        r.Entries.All(e => !string.IsNullOrEmpty(e.ContentHashBlake2b)).Should().BeTrue(Reason("entry-hash-empty"));
        r.Entries.All(e => e.ByteCount > 0).Should().BeTrue(Reason("entry-bytes-zero"));
    }

    [Fact]
    public void G_BMV_9_missing_repo_root_throws()
    {
        if (!Active) return;
        Action act = () => MemoryCoverageSigner.Mint(Path.Combine(Path.GetTempPath(), "no-such-cinema-os-root"), D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("missing-root-accepted"));
    }

    [Fact]
    public void G_BMV_10_entry_hash_tamper_breaks_verify()
    {
        if (!Active) return;
        var r = MemoryCoverageSigner.Mint(RepoRoot(), D, E, N);
        var tampered = r with { EntryListHashBlake2b = new string('0', r.EntryListHashBlake2b.Length) };
        MemoryCoverageSigner.Verify(tampered, E, N).Should().BeFalse(Reason("entry-list-tamper-accepted"));
    }

    [Fact]
    public void G_BMV_11_mandatory_present_drift_breaks_verify()
    {
        if (!Active) return;
        var r = MemoryCoverageSigner.Mint(RepoRoot(), D, E, N);
        var tampered = r with { MandatoryPresentCount = r.MandatoryPresentCount - 1 };
        MemoryCoverageSigner.Verify(tampered, E, N).Should().BeFalse(Reason("mandatory-present-drift-accepted"));
    }

    [Fact]
    public void G_BMV_12_receipt_hash_tamper_breaks_verify()
    {
        if (!Active) return;
        var r = MemoryCoverageSigner.Mint(RepoRoot(), D, E, N);
        var tampered = r with { ReceiptHashBlake2b = new string('0', r.ReceiptHashBlake2b.Length) };
        MemoryCoverageSigner.Verify(tampered, E, N).Should().BeFalse(Reason("receipt-hash-tamper-accepted"));
    }
}
