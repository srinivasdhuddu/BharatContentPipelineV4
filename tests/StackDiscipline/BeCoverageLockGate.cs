// Bharat Cinema OS · BE-1..BE-22 coverage lock gate.
//
// Falsifies the BeRowBinding + BeCoverageManifest substrate and the
// CanonicalBeCoverageManifest 22-row table. This is the
// machine-checkable receipt for the standing promise: every BE row
// has a shipped/locked tool with an owning task file — no gap, no
// surprise mid-implementation.
//
// 14 facts. 2 ungated structural pins. Rest gated on
// RUN_BE_COVERAGE_LOCK=1.
//
// Reason-trace Ns = "stack.be-coverage.lock".

namespace StackDiscipline.BeCoverage;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Stack.BeCoverage.V1;
using Xunit;

public sealed class BeCoverageLockGate
{
    public const string Ns      = "stack.be-coverage.lock";
    public const string EnvFlag = "RUN_BE_COVERAGE_SUBSTRATE_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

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

    // ─── G-BEC-1 (ungated): pins ────────────────────────────────────
    [Fact]
    public void G_BEC_1_pins()
    {
        EnvFlag.Should().Be("RUN_BE_COVERAGE_SUBSTRATE_LOCK", Reason("env-flag-renamed"));
        Ns.Should().Be("stack.be-coverage.lock", Reason("ns-renamed"));
        BeRowBinding.SchemaTag.Should().Be("rcos.stack.be-coverage.row.v1",
            Reason("row-schema-renamed"));
        BeCoverageManifest.SchemaTag.Should().Be("rcos.stack.be-coverage.manifest.v1",
            Reason("manifest-schema-renamed"));
        BeCoverageManifest.ExpectedRowCount.Should().Be(22,
            Reason("row-count-must-be-22"));
    }

    // ─── G-BEC-2 (ungated): status enum spellings + reason-trace ────
    [Fact]
    public void G_BEC_2_status_spellings_and_reason_trace()
    {
        BeRowBinding.StatusShipped         .Should().Be("shipped",          Reason("status-shipped-renamed"));
        BeRowBinding.StatusPartiallyShipped.Should().Be("partially-shipped",Reason("status-partial-renamed"));
        BeRowBinding.StatusLocked          .Should().Be("locked",           Reason("status-locked-renamed"));
        BeRowBinding.StatusNotStarted      .Should().Be("not-started",      Reason("status-not-started-renamed"));
        BeRowBinding.StatusHeld            .Should().Be("held",             Reason("status-held-renamed"));

        BeCoverageSigner.NsRow     .Should().Be("rcos.stack.be-coverage.row",      Reason("row-ns-renamed"));
        BeCoverageSigner.NsManifest.Should().Be("rcos.stack.be-coverage.manifest", Reason("manifest-ns-renamed"));
        BeCoverageSigner.ReasonRow("x")     .Should().StartWith("rcos.stack.be-coverage.row|",      Reason("row-reason-prefix"));
        BeCoverageSigner.ReasonManifest("x").Should().StartWith("rcos.stack.be-coverage.manifest|", Reason("manifest-reason-prefix"));
    }

    // ─── G-BEC-3: locked row round-trip ─────────────────────────────
    [Fact]
    public void G_BEC_3_locked_row_round_trip()
    {
        if (!Active) return;
        var r = BeCoverageSigner.MintRow(
            beId: 1, name: "test", layer: "L1",
            owningTaskRelativePath: "src/MyBrotherMemory/TASK_X.md",
            shipStatus: BeRowBinding.StatusLocked,
            primaryTool: "tool", ownerService: "svc",
            honestGap: "gap",
            d: D, eExp: E, n: N);
        BeCoverageSigner.VerifyRow(r, E, N).Should().BeTrue(Reason("locked-row-verify-failed"));
    }

    // ─── G-BEC-4: shipped row must have empty honest-gap ────────────
    [Fact]
    public void G_BEC_4_shipped_rejects_gap()
    {
        if (!Active) return;
        var act = () => BeCoverageSigner.MintRow(
            beId: 1, name: "t", layer: "L1",
            owningTaskRelativePath: "src/X.md",
            shipStatus: BeRowBinding.StatusShipped,
            primaryTool: "tool", ownerService: "svc",
            honestGap: "non-empty-gap",
            d: D, eExp: E, n: N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*shipped-must-have-no-honest-gap*",
                        Reason("shipped-allowed-non-empty-gap"));
    }

    // ─── G-BEC-5: held row must have no task path ───────────────────
    [Fact]
    public void G_BEC_5_held_rejects_task_path()
    {
        if (!Active) return;
        var act = () => BeCoverageSigner.MintRow(
            beId: 22, name: "t", layer: "L4",
            owningTaskRelativePath: "src/X.md",
            shipStatus: BeRowBinding.StatusHeld,
            primaryTool: "tool", ownerService: "svc",
            honestGap: "held-because-deps-not-landed",
            d: D, eExp: E, n: N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*held-must-have-no-task-path*",
                        Reason("held-allowed-task-path"));
    }

    // ─── G-BEC-6: locked row without honest-gap rejected ────────────
    [Fact]
    public void G_BEC_6_locked_requires_honest_gap()
    {
        if (!Active) return;
        var act = () => BeCoverageSigner.MintRow(
            beId: 1, name: "t", layer: "L1",
            owningTaskRelativePath: "src/X.md",
            shipStatus: BeRowBinding.StatusLocked,
            primaryTool: "tool", ownerService: "svc",
            honestGap: "",
            d: D, eExp: E, n: N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*locked-missing-honest-gap*",
                        Reason("locked-allowed-empty-gap"));
    }

    // ─── G-BEC-7: be-id out-of-range rejected ───────────────────────
    [Fact]
    public void G_BEC_7_be_id_bounds()
    {
        if (!Active) return;
        var act = () => BeCoverageSigner.MintRow(
            beId: 23, name: "t", layer: "L1",
            owningTaskRelativePath: "",
            shipStatus: BeRowBinding.StatusHeld,
            primaryTool: "tool", ownerService: "svc",
            honestGap: "g",
            d: D, eExp: E, n: N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*be-id-out-of-range:23*",
                        Reason("be-id-23-accepted"));
    }

    // ─── G-BEC-8: canonical manifest round-trip ─────────────────────
    [Fact]
    public void G_BEC_8_canonical_manifest_round_trip()
    {
        if (!Active) return;
        var m = CanonicalBeCoverageManifest.Mint(D, E, N);
        m.Rows.Count.Should().Be(22, Reason("row-count-wrong"));
        m.ManifestHashBlake2b.Should().NotBeNullOrWhiteSpace(Reason("manifest-hash-empty"));
        m.SignatureHex.Should().NotBeNullOrWhiteSpace(Reason("manifest-sig-empty"));
        BeCoverageSigner.VerifyManifest(m, E, N).Should().BeTrue(
            Reason("canonical-manifest-verify-failed"));
    }

    // ─── G-BEC-9: every non-held owning-task file exists on disk ────
    [Fact]
    public void G_BEC_9_owning_tasks_exist_on_disk()
    {
        if (!Active) return;
        var root = RepoRoot();
        var m = CanonicalBeCoverageManifest.Mint(D, E, N);
        var missing = new List<string>();
        foreach (var r in m.Rows)
        {
            if (r.ShipStatus == BeRowBinding.StatusHeld) continue;
            if (string.IsNullOrEmpty(r.OwningTaskRelativePath)) continue;
            var abs = Path.Combine(root, r.OwningTaskRelativePath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(abs)) missing.Add($"BE-{r.BeId}:{r.OwningTaskRelativePath}");
        }
        missing.Should().BeEmpty(Reason("owning-task-missing-on-disk"));
    }

    // ─── G-BEC-10: counts consistent ────────────────────────────────
    [Fact]
    public void G_BEC_10_counts_consistent()
    {
        if (!Active) return;
        var m = CanonicalBeCoverageManifest.Mint(D, E, N);
        m.ShippedCount         .Should().Be(m.Rows.Count(r => r.ShipStatus == BeRowBinding.StatusShipped),          Reason("shipped-count"));
        m.PartiallyShippedCount.Should().Be(m.Rows.Count(r => r.ShipStatus == BeRowBinding.StatusPartiallyShipped), Reason("partial-count"));
        m.LockedCount          .Should().Be(m.Rows.Count(r => r.ShipStatus == BeRowBinding.StatusLocked),           Reason("locked-count"));
        m.NotStartedCount      .Should().Be(m.Rows.Count(r => r.ShipStatus == BeRowBinding.StatusNotStarted),       Reason("not-started-count"));
        m.HeldCount            .Should().Be(m.Rows.Count(r => r.ShipStatus == BeRowBinding.StatusHeld),             Reason("held-count"));
        (m.ShippedCount + m.PartiallyShippedCount + m.LockedCount + m.NotStartedCount + m.HeldCount)
            .Should().Be(22, Reason("counts-do-not-sum-to-22"));
    }

    // ─── G-BEC-11: tamper breaks manifest verify ────────────────────
    [Fact]
    public void G_BEC_11_tamper_breaks_manifest()
    {
        if (!Active) return;
        var m = CanonicalBeCoverageManifest.Mint(D, E, N);
        var rows = m.Rows.ToArray();
        var first = rows[0];
        rows[0] = first with { Name = first.Name + "-tampered" };
        var tampered = m with { Rows = rows };
        BeCoverageSigner.VerifyManifest(tampered, E, N).Should().BeFalse(Reason("tamper-not-detected"));
    }

    // ─── G-BEC-12: order-violation rejected ─────────────────────────
    [Fact]
    public void G_BEC_12_order_violation_rejected()
    {
        if (!Active) return;
        var rows = Enumerable.Range(1, 22).Select(i =>
            BeCoverageSigner.MintRow(
                beId: i, name: $"r{i}", layer: "L1",
                owningTaskRelativePath: "",
                shipStatus: BeRowBinding.StatusHeld,
                primaryTool: "t", ownerService: "s",
                honestGap: "g",
                d: D, eExp: E, n: N)).ToList();
        (rows[0], rows[1]) = (rows[1], rows[0]);
        var act = () => BeCoverageSigner.MintManifest(rows, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*row-order-violation*",
                        Reason("order-not-pinned"));
    }

    // ─── G-BEC-13: row-count != 22 rejected ─────────────────────────
    [Fact]
    public void G_BEC_13_row_count_pinned()
    {
        if (!Active) return;
        var rows = Enumerable.Range(1, 21).Select(i =>
            BeCoverageSigner.MintRow(
                beId: i, name: $"r{i}", layer: "L1",
                owningTaskRelativePath: "",
                shipStatus: BeRowBinding.StatusHeld,
                primaryTool: "t", ownerService: "s",
                honestGap: "g",
                d: D, eExp: E, n: N)).ToList();
        var act = () => BeCoverageSigner.MintManifest(rows, D, E, N);
        act.Should().Throw<InvalidOperationException>()
           .WithMessage("*row-count-must-be-22:21*",
                        Reason("row-count-21-accepted"));
    }

    // ─── G-BEC-14: canonical headline matches substrate-truth refresh ──
    [Fact]
    public void G_BEC_14_canonical_headline_matches_substrate_truth_2026_06_01_wave_16()
    {
        if (!Active) return;
        var m = CanonicalBeCoverageManifest.Mint(D, E, N);
        // Substrate-truth refresh 2026-06-01 BE-COVERAGE-SUBSTRATE-REFRESH.2:
        // After REFRESH.1 the count was 0/13/9/0/0 (BE-12..22 honest).
        // REFRESH.2 honestly re-statuses BE-1..7 + BE-10..11 from Locked
        // to PartiallyShipped because their .NET substrate kernels are
        // sealed on disk under matching N-ladder + Tier 2/6 LockGates
        // (Stage-1 sealed; Stage-2 native bridges named per honestGap):
        //   shipped=0, partial=22, locked=0, notStarted=0, held=0.
        // BE-8 + BE-9 were already partially-shipped → manifest is now
        // honest end-to-end: every row admits its Stage-2 owed work.
        // Headline rolls with substrate truth — vow #4 brutal honesty.
        m.ShippedCount         .Should().Be(0,  Reason($"shipped-must-be-0:{m.ShippedCount}"));
        m.PartiallyShippedCount.Should().Be(22, Reason($"partial-must-be-22:{m.PartiallyShippedCount}"));
        m.LockedCount          .Should().Be(0,  Reason($"locked-must-be-0:{m.LockedCount}"));
        m.NotStartedCount      .Should().Be(0,  Reason($"not-started-must-be-0:{m.NotStartedCount}"));
        m.HeldCount            .Should().Be(0,  Reason($"held-must-be-0:{m.HeldCount}"));
    }
}
