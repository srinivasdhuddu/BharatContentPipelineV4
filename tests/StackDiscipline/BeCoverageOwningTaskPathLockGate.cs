// Bharat Cinema OS · BE-coverage owning-task path existence lock.
//
// Closes the BE-coverage equivalent of the AIM substrate-path hole:
// CanonicalBeCoverageManifest pins 22 OwningTaskRelativePath strings
// (under src/MyBrotherMemory/ or src/CompletedAlready/TasksUntillNow/)
// as the locus of work for each Bharat-Engine row. Until today nothing
// asserted those paths actually existed on disk. A silent rename or
// archive sweep that missed a row would break receipt-of-receipts
// honesty without surfacing any test failure.
//
// Important nuances (honesty):
//   1. Some BE rows legitimately share an owning-task file (e.g.
//      BE-7 + BE-8 both point at TASK_BHARAT_ENGINE_BE7_BE8.md),
//      so per-row distinctness is NOT asserted.
//   2. Rows with shipStatus == "held" legitimately carry an empty
//      OwningTaskRelativePath (the task spec itself is held until
//      upstream lands). The path-existence/line-floor/prefix facts
//      below explicitly skip held rows. The honesty contract on
//      held rows is enforced ELSEWHERE: BeCoverageSigner.MintRow
//      validates an empty path is ONLY legal when status == held.
//
// 6 facts. 2 ungated structural pins + 4 IO facts gated on
// RUN_BE_COVERAGE_OWNING_TASK_PATH_LOCK=1.
//
// Reason-trace Ns = "be.coverage.owning.task.path.lock".

namespace StackDiscipline.BeCoverage;

using System;
using System.IO;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Stack.BeCoverage.V1;
using Xunit;

public sealed class BeCoverageOwningTaskPathLockGate
{
    public const string Ns      = "be.coverage.owning.task.path.lock";
    public const string EnvFlag = "RUN_BE_COVERAGE_OWNING_TASK_PATH_LOCK";

    /// <summary>
    /// Minimum non-blank line floor under which an owning-task file
    /// is considered "hollow / stubbed-out" rather than real spec.
    /// Calibrated against actual repo state at this wave's mint
    /// (June 2026); a small floor catches deletion-to-stub without
    /// rejecting honest brief tasks.
    /// </summary>
    public const int MinOwningTaskLineFloor = 10;

    /// <summary>
    /// Allowed parent directories for owning-task paths. Catches an
    /// accidental introduction of a path outside the brother-curated
    /// task-spec area (e.g. someone pointing a row at /tests/ or
    /// /src/SharedLibrary/).
    /// </summary>
    public static readonly string[] AllowedOwningTaskPrefixes =
    {
        "src/MyBrotherMemory/",
        "src/CompletedAlready/TasksUntillNow/",
    };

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

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    // ─── G-BCOT-1 (ungated): structural pins ────────────────────────
    [Fact]
    public void G_BCOT_1_pins()
    {
        EnvFlag.Should().Be("RUN_BE_COVERAGE_OWNING_TASK_PATH_LOCK", Reason("env-flag-renamed"));
        Ns.Should().Be("be.coverage.owning.task.path.lock",         Reason("ns-renamed"));
        MinOwningTaskLineFloor.Should().Be(10,                       Reason("line-floor-changed-without-audit"));
        AllowedOwningTaskPrefixes.Should().Equal(new[]
        {
            "src/MyBrotherMemory/",
            "src/CompletedAlready/TasksUntillNow/",
        }, Reason("allowed-prefix-list-drift"));
    }

    // ─── G-BCOT-2 (ungated): canonical manifest mints with 22 rows ──
    [Fact]
    public void G_BCOT_2_manifest_has_22_rows()
    {
        var m = CanonicalBeCoverageManifest.Mint(D, E, N);
        m.Rows.Count.Should().Be(22, Reason("row-count-drift"));
        m.Rows.Select(r => r.BeId).Should().Equal(Enumerable.Range(1, 22),
                                                  Reason("be-id-order-drift"));
    }

    // ─── G-BCOT-3: every non-held row's path is under an allowed prefix ──
    [Fact]
    public void G_BCOT_3_every_non_held_path_under_allowed_prefix()
    {
        if (!Active) return;
        var m = CanonicalBeCoverageManifest.Mint(D, E, N);
        foreach (var r in m.Rows.Where(r => r.ShipStatus != BeRowBinding.StatusHeld))
        {
            var rel = r.OwningTaskRelativePath;
            rel.Should().NotBeNullOrWhiteSpace(
                Reason($"be-{r.BeId}-non-held-row-has-empty-path"));
            var ok  = AllowedOwningTaskPrefixes.Any(p => rel.StartsWith(p, StringComparison.Ordinal));
            ok.Should().BeTrue(Reason($"be-{r.BeId}-path-outside-allowed-prefixes:{rel}"));
        }
    }

    // ─── G-BCOT-4: every distinct non-held owning-task path exists on disk ──
    [Fact]
    public void G_BCOT_4_every_distinct_non_held_path_exists_on_disk()
    {
        if (!Active) return;
        var root = RepoRoot();
        var m = CanonicalBeCoverageManifest.Mint(D, E, N);
        var distinctPaths = m.Rows.Where(r => r.ShipStatus != BeRowBinding.StatusHeld)
                                  .Select(r => r.OwningTaskRelativePath)
                                  .Where(p => !string.IsNullOrWhiteSpace(p))
                                  .Distinct(StringComparer.Ordinal)
                                  .ToList();
        foreach (var rel in distinctPaths)
        {
            var abs = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
            File.Exists(abs).Should().BeTrue(
                Reason($"owning-task-path-missing:{rel}"));
        }
    }

    // ─── G-BCOT-5: every distinct non-held owning-task file meets line floor ──
    [Fact]
    public void G_BCOT_5_every_distinct_non_held_path_meets_line_floor()
    {
        if (!Active) return;
        var root = RepoRoot();
        var m = CanonicalBeCoverageManifest.Mint(D, E, N);
        var distinctPaths = m.Rows.Where(r => r.ShipStatus != BeRowBinding.StatusHeld)
                                  .Select(r => r.OwningTaskRelativePath)
                                  .Where(p => !string.IsNullOrWhiteSpace(p))
                                  .Distinct(StringComparer.Ordinal)
                                  .ToList();
        foreach (var rel in distinctPaths)
        {
            var abs = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
            var lines = File.ReadAllLines(abs).Length;
            lines.Should().BeGreaterThanOrEqualTo(MinOwningTaskLineFloor,
                Reason($"owning-task-below-line-floor:{rel}:lines={lines}:floor={MinOwningTaskLineFloor}"));
        }
    }

    // ─── G-BCOT-6: held rows MUST carry empty OwningTaskRelativePath ───
    //
    // Mirror constraint: per the canonical-manifest convention,
    // held rows have no on-disk task spec yet (task file held until
    // upstream lands). Catches a row being silently flipped to held
    // while still pointing at a real (now-orphaned) path, or a
    // non-held row sneaking through with empty path.
    [Fact]
    public void G_BCOT_6_held_rows_have_empty_path_others_have_non_empty()
    {
        if (!Active) return;
        var m = CanonicalBeCoverageManifest.Mint(D, E, N);
        foreach (var r in m.Rows)
        {
            if (r.ShipStatus == BeRowBinding.StatusHeld)
            {
                string.IsNullOrWhiteSpace(r.OwningTaskRelativePath).Should().BeTrue(
                    Reason($"be-{r.BeId}-held-row-with-non-empty-path:{r.OwningTaskRelativePath}"));
            }
            else
            {
                string.IsNullOrWhiteSpace(r.OwningTaskRelativePath).Should().BeFalse(
                    Reason($"be-{r.BeId}-non-held-row-with-empty-path"));
            }
        }
    }
}
