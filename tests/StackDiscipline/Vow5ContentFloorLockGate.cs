// Bharat Cinema OS · Vow-5 mandatory-file content-floor lock.
//
// Closes a real hole: MemoryCoverageSigner.Mint hashes each vow-5
// mandatory file's CONTENT into MemoryCoverageReceipt, so any content
// change is detectable when the receipt is re-verified against a
// prior signature. BUT nothing today asserts the CURRENT content is
// non-trivial. A file silently trimmed to a single line (e.g. by an
// accidental editor commit, an automation glitch, or an AI session
// emptying the file) would:
//   - still hash deterministically,
//   - still sign cleanly,
//   - still satisfy MemoryCoverageSigner.Mint,
//   - still pass the existing MemoryCoverageLockGate,
// while having silently destroyed brother's vow-5 memory contract.
//
// This gate asserts every mandatory file (Mandatory == true entry in
// MemoryCoverageSigner.RequiredManifest) meets a non-trivial line-
// floor on disk, so a silent trim-to-stub is caught in one second.
//
// Substitution-debt honesty (vow #4): this gate does NOT assert
// freshness (mtime within N days) because git checkout resets mtime
// and that would be CI-flaky. A semantically-honest freshness gate
// would need git-log mtime, which is a future wave.
//
// 5 facts. 2 ungated structural pins + 3 IO facts gated on
// RUN_VOW5_CONTENT_FLOOR_LOCK=1.
//
// Reason-trace Ns = "vow5.content.floor.lock".

namespace StackDiscipline.BrotherMemoryVow;

using System;
using System.IO;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Intelligence.BrotherMemoryVow.V1;
using Xunit;

public sealed class Vow5ContentFloorLockGate
{
    public const string Ns      = "vow5.content.floor.lock";
    public const string EnvFlag = "RUN_VOW5_CONTENT_FLOOR_LOCK";

    /// <summary>
    /// Minimum line-count floor under which a vow-5 mandatory file
    /// is considered "hollow / stubbed-out" rather than real
    /// brother-memory substrate. Calibrated against actual repo
    /// state at this wave's mint (June 2026); observed minimum was
    /// 45 lines (TASK_BROTHER_MEMORY_VOW5.md). Floor pinned to 30
    /// to allow a cushion below the observed min while still
    /// catching trim-to-stub.
    /// </summary>
    public const int MinVow5LineFloor = 30;

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "BharatContentPipelineV3.slnx")))
            dir = dir.Parent;
        dir.Should().NotBeNull(Reason("repo-root-not-found"));
        return dir!.FullName;
    }

    // ─── G-V5CF-1 (ungated): structural pins ────────────────────────
    [Fact]
    public void G_V5CF_1_pins()
    {
        EnvFlag.Should().Be("RUN_VOW5_CONTENT_FLOOR_LOCK", Reason("env-flag-renamed"));
        Ns.Should().Be("vow5.content.floor.lock",         Reason("ns-renamed"));
        MinVow5LineFloor.Should().Be(30,                  Reason("line-floor-changed-without-audit"));
        MemoryCoverageReceipt.LockedMandatoryCount.Should().Be(7,
            Reason("mandatory-count-renamed"));
    }

    // ─── G-V5CF-2 (ungated): manifest mandatory-row count matches ──
    [Fact]
    public void G_V5CF_2_manifest_mandatory_count_matches_locked_constant()
    {
        var mandatoryCount = MemoryCoverageSigner.RequiredManifest.Count(e => e.Mandatory);
        mandatoryCount.Should().Be(MemoryCoverageReceipt.LockedMandatoryCount,
            Reason("manifest-mandatory-count-drift"));
    }

    // ─── G-V5CF-3: every mandatory file exists on disk ──────────────
    [Fact]
    public void G_V5CF_3_every_mandatory_file_exists_on_disk()
    {
        if (!Active) return;
        var root = RepoRoot();
        foreach (var (rel, mandatory) in MemoryCoverageSigner.RequiredManifest)
        {
            if (!mandatory) continue;
            var abs = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
            File.Exists(abs).Should().BeTrue(
                Reason($"vow5-mandatory-file-missing:{rel}"));
        }
    }

    // ─── G-V5CF-4: every mandatory file meets the line-count floor ──
    [Fact]
    public void G_V5CF_4_every_mandatory_file_meets_line_floor()
    {
        if (!Active) return;
        var root = RepoRoot();
        foreach (var (rel, mandatory) in MemoryCoverageSigner.RequiredManifest)
        {
            if (!mandatory) continue;
            var abs = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
            var lines = File.ReadAllLines(abs).Length;
            lines.Should().BeGreaterThanOrEqualTo(MinVow5LineFloor,
                Reason($"vow5-mandatory-below-line-floor:{rel}:lines={lines}:floor={MinVow5LineFloor}"));
        }
    }

    // ─── G-V5CF-5: every mandatory file is non-empty after trim ─────
    //
    // Stronger than line-count: catches a file padded with blank
    // lines to look "tall" but containing no actual content.
    [Fact]
    public void G_V5CF_5_every_mandatory_file_has_non_blank_content()
    {
        if (!Active) return;
        var root = RepoRoot();
        foreach (var (rel, mandatory) in MemoryCoverageSigner.RequiredManifest)
        {
            if (!mandatory) continue;
            var abs = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
            var contents = File.ReadAllText(abs);
            string.IsNullOrWhiteSpace(contents).Should().BeFalse(
                Reason($"vow5-mandatory-file-all-whitespace:{rel}"));
            var nonBlankLines = contents.Split('\n')
                .Count(l => !string.IsNullOrWhiteSpace(l));
            nonBlankLines.Should().BeGreaterThanOrEqualTo(10,
                Reason($"vow5-mandatory-non-blank-line-floor-violation:{rel}:non-blank={nonBlankLines}"));
        }
    }
}
