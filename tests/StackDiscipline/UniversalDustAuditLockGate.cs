// Bharat Cinema OS · N31 Wave N31.5 — Universal Dust Audit lock-gate.
//
// Brother's standing mandate: "no compromise for universal cinema os
// and no hardcoded". This gate enforces MONOTONIC DECREASE of pilot-
// token contamination on the universal-product surface (`src/`).
//
// Baseline 2026-05-31: 170 hits across 27 files (see
// UniversalDustAuditBaseline). Every subsequent run must observe a
// per-file count ≤ baseline AND no NEW file with hits. Violations
// flip the receipt Status to "regressed" with FailedPath naming the
// first offender, and the env-gated assertions RED-flag the build.
//
// Env flag: RUN_N31_5_UNIVERSAL_DUST_AUDIT_LOCK=1
//
// Ns: cinema.dust.audit.lock

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Dust.V1;
using Xunit;

namespace StackDiscipline;

public sealed class UniversalDustAuditLockGate
{
    private const string Ns      = "cinema.dust.audit.lock";
    private const string EnvFlag = "RUN_N31_5_UNIVERSAL_DUST_AUDIT_LOCK";

    // Charter fixture RSA triple.
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static bool ShouldRun() =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string RepoRoot()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null && !File.Exists(Path.Combine(d.FullName, "BharatContentPipelineV3.slnx")))
            d = d.Parent;
        if (d is null) throw new InvalidOperationException($"{Ns}:repo-root-not-found");
        return d.FullName;
    }

    private static string SrcRoot() => Path.Combine(RepoRoot(), "src");

    // ─── ungated structural pins ─────────────────────────────────────

    [Fact]
    public void G_N31_5_1_CensusNsIsExact()
    {
        UniversalDustAuditCensus.Ns.Should().Be("cinema.dust.audit");
    }

    [Fact]
    public void G_N31_5_2_BaselineGrandTotalIs12()
    {
        UniversalDustAuditBaseline.GrandTotal.Should().Be(12);
        UniversalDustAuditBaseline.PerFile.Values.Sum().Should().Be(12);
    }

    [Fact]
    public void G_N31_5_3_BaselineFileCountIs1()
    {
        UniversalDustAuditBaseline.FileCount.Should().Be(1);
        UniversalDustAuditBaseline.PerFile.Count.Should().Be(1);
    }

    [Fact]
    public void G_N31_5_4_PilotTokensCountIs7()
    {
        UniversalDustAuditBaseline.PilotTokens.Length.Should().Be(7);
        UniversalDustAuditBaseline.PilotTokens.Should().BeEquivalentTo(new[]
            { "krishna", "arjuna", "kurukshetra", "mahabharata", "bhagavad", "rama", "sita" });
    }

    [Fact]
    public void G_N31_5_5_AllowedTagTokensMirrorPhaseUManifest()
    {
        UniversalDustAuditBaseline.AllowedCommentTagTokens.Should().BeEquivalentTo(new[]
            { "AIM-REF:", "FORBIDDEN-LITERAL-ALLOWED:", "QUARANTINE-PILOT:" });
    }

    // ─── env-gated live-scan facts ───────────────────────────────────

    [Fact]
    public void G_N31_5_6_LiveScanEqualsBaseline()
    {
        if (!ShouldRun()) return;
        var observed = UniversalDustAuditCensus.CountPerFile(SrcRoot());
        observed.Values.Sum().Should().BeLessOrEqualTo(UniversalDustAuditBaseline.GrandTotal,
            because: "universal-product dust must monotonically decrease");
    }

    [Fact]
    public void G_N31_5_7_NoFileExceedsBaseline()
    {
        if (!ShouldRun()) return;
        var observed = UniversalDustAuditCensus.CountPerFile(SrcRoot());
        foreach (var (path, count) in observed)
        {
            var baseline = UniversalDustAuditBaseline.PerFile.TryGetValue(path, out var b) ? b : 0;
            count.Should().BeLessOrEqualTo(baseline,
                because: $"{path} inflated dust above baseline ({count} > {baseline}) — universal-cinema-os no-hardcoded vow broken");
        }
    }

    [Fact]
    public void G_N31_5_8_NoNewFileWithHits()
    {
        if (!ShouldRun()) return;
        var observed = UniversalDustAuditCensus.CountPerFile(SrcRoot());
        var baselinePaths = UniversalDustAuditBaseline.PerFile.Keys;
        var newOnes = observed.Keys.Where(p => !baselinePaths.Contains(p, StringComparer.OrdinalIgnoreCase)).ToArray();
        newOnes.Should().BeEmpty(
            because: "NEW src/ files with pilot tokens are forbidden — universal-product surface must stay clean");
    }

    [Fact]
    public void G_N31_5_9_MintProducesMonotonicOkAtBaseline()
    {
        if (!ShouldRun()) return;
        var observed = UniversalDustAuditCensus.CountPerFile(SrcRoot());
        var receipt  = UniversalDustAuditCensus.Mint(observed, D, E, N);
        receipt.Status.Should().Be(UniversalDustAuditReceipt.StatusOk);
        receipt.FailedPath.Should().BeEmpty();
        UniversalDustAuditCensus.Verify(receipt, E, N).Should().BeTrue();
    }

    [Fact]
    public void G_N31_5_10_MintReplayIsByteIdentical()
    {
        if (!ShouldRun()) return;
        var observed = UniversalDustAuditCensus.CountPerFile(SrcRoot());
        var r1 = UniversalDustAuditCensus.Mint(observed, D, E, N);
        var r2 = UniversalDustAuditCensus.Mint(observed, D, E, N);
        r1.DustHashBlake2b.Should().Be(r2.DustHashBlake2b);
        r1.SignatureHex.Should().Be(r2.SignatureHex);
    }

    [Fact]
    public void G_N31_5_11_TamperBreaksVerify()
    {
        if (!ShouldRun()) return;
        var observed = UniversalDustAuditCensus.CountPerFile(SrcRoot());
        var receipt  = UniversalDustAuditCensus.Mint(observed, D, E, N);
        var tampered = receipt with { GrandTotalObserved = receipt.GrandTotalObserved + 1 };
        UniversalDustAuditCensus.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void G_N31_5_12_SyntheticRegressionFlipsStatus()
    {
        if (!ShouldRun()) return;
        // Build a synthetic observed dictionary that inflates one baseline row.
        var fake = UniversalDustAuditBaseline.PerFile.ToDictionary(
            kv => kv.Key, kv => kv.Value, StringComparer.OrdinalIgnoreCase);
        var firstPath = UniversalDustAuditBaseline.PerFile.Keys.First();
        fake[firstPath] += 1;

        var receipt = UniversalDustAuditCensus.Mint(fake, D, E, N);
        receipt.Status.Should().Be(UniversalDustAuditReceipt.StatusRegressed);
        receipt.FailedPath.Should().Be(firstPath);
        UniversalDustAuditCensus.Verify(receipt, E, N).Should().BeTrue();
    }

    [Fact]
    public void G_N31_5_13_SyntheticNewFileTripsRegression()
    {
        if (!ShouldRun()) return;
        var fake = UniversalDustAuditBaseline.PerFile.ToDictionary(
            kv => kv.Key, kv => kv.Value, StringComparer.OrdinalIgnoreCase);
        fake["src/Hypothetical/NewFile.cs"] = 1;

        var receipt = UniversalDustAuditCensus.Mint(fake, D, E, N);
        receipt.Status.Should().Be(UniversalDustAuditReceipt.StatusRegressed);
        receipt.FailedPath.Should().Be("src/Hypothetical/NewFile.cs");
    }
}
