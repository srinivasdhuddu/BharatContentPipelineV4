// Bharat Cinema OS · BE-row substrate-path enumeration lock.
//
// Wave BE-SUBSTRATE-ENUMERATION.1 — direct successor to
// BE-COVERAGE-SUBSTRATE-REFRESH.1 (commit 64e15e3) which honestly
// re-statused BE-12..22 from NotStarted/Held → PartiallyShipped
// because the Tier 3.1..3.6 + Tier 5.3..5.7 substrate files are
// sealed on disk. THAT wave moved the status enum. This wave is the
// on-disk enumeration receipt: for every row whose status was
// refreshed, the cited substrate path MUST resolve to a real,
// non-trivial source file. Without this gate, a silent rename or
// stub-out would leave the manifest declaring PartiallyShipped
// while the substrate file was gone or hollow.
//
// MyBrotherMemory authority: TASK_INDEX_2026_05_31.md row
//   `TASK_BE_COVERAGE_SUFFICIENCY.md` 🟡 OPEN-PARTIAL SCHEDULED-N32:
//   "produce signed BeCoverageManifest listing every BE row →
//    its sealed substrate path".
//
// 5 facts. 2 ungated structural pins + 3 IO facts gated on
// RUN_BE_SUBSTRATE_ENUMERATION_LOCK=1.
//
// Reason-trace Ns = "be.substrate.enumeration.lock".

namespace StackDiscipline.BeCoverage;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Stack.BeCoverage.V1;
using Xunit;

public sealed class BeSubstrateEnumerationLockGate
{
    public const string Ns      = "be.substrate.enumeration.lock";
    public const string EnvFlag = "RUN_BE_SUBSTRATE_ENUMERATION_LOCK";

    /// <summary>
    /// Minimum line floor under which a pinned BE substrate file is
    /// considered "hollow / stubbed-out". Each of the 11 enumerated
    /// rows points at a real engine kernel (LivedStateEvolutionEngine,
    /// EcpePropagator, BrfKernel, ResonanceKernel, etc.) which are
    /// each substantially larger than 100 lines. Floor = 50 leaves a
    /// generous cushion while still catching deletion-to-stub.
    /// </summary>
    public const int MinSubstrateLineFloor = 50;

    /// <summary>
    /// Row count enumerated by this gate. Expanded in wave
    /// BE-SUBSTRATE-ENUMERATION.3 from 21 → 22: BE-8 (Tile Render
    /// Graph) added because Trg/V1/Graph/TrgGate.cs (82 lines) is
    /// the canonical composition-violation audit entry for the
    /// 7-file TRG substrate sealed under N14 TrgLockGate (12 facts
    /// under RUN_N14_LOCK). With BE-8 enumerated, this gate now
    /// witnesses ALL 22 BE rows — zero exclusions remain.
    /// </summary>
    public const int ExpectedEnumeratedRowCount = 22;

    /// <summary>
    /// Pinned BE-id → substrate relative path map. Each path was
    /// verified existent on disk during wave BE-COVERAGE-SUBSTRATE-
    /// REFRESH.1 (BE-12..22, 2026-06-01) and wave
    /// BE-COVERAGE-SUBSTRATE-REFRESH.2 (BE-1..7 + BE-10..11, 2026-06-01).
    /// </summary>
    public static readonly IReadOnlyDictionary<int, string> ExpectedSubstrate =
        new SortedDictionary<int, string>
        {
            // BE-1..7 + BE-10..11 (REFRESH.2 wave 16)
            [1]  = "src/SharedLibrary/Intelligence/Render/V1/Rarg/RarFilmBundleSigner.cs",
            [2]  = "src/SharedLibrary/Intelligence/Bpf/V1/Container/BpfGate.cs",
            [3]  = "src/SharedLibrary/Intelligence/Ras/V1/Sampler/RasSamplePlanner.cs",
            [4]  = "src/SharedLibrary/Intelligence/Bu/V1/Upscaler/BuUpscaler.cs",
            [5]  = "src/SharedLibrary/Intelligence/Bal/V1/Lattice/BalSolver.cs",
            [6]  = "src/SharedLibrary/Intelligence/Kvl/V1/Library/KaranaVerbBaker.cs",
            [7]  = "src/SharedLibrary/Intelligence/Cas/V1/Shader/CasShaderEvaluator.cs",
            // BE-8 (ENUMERATION.3 wave 18): N14 TrgGate composition-violation audit kernel
            [8]  = "src/SharedLibrary/Intelligence/Trg/V1/Graph/TrgGate.cs",
            // BE-9 (ENUMERATION.2 wave 17): Tier 6.6 DeterministicWatchdog sealed kernel
            [9]  = "src/SharedLibrary/Intelligence/Watchdog/V1/DeterministicWatchdog.cs",
            [10] = "src/SharedLibrary/Intelligence/Bse/V1/Raga/RagaCatalogueSigner.cs",
            [11] = "src/SharedLibrary/Intelligence/Ccl/V1/Comprehension/CinematicComprehensionDigestSigner.cs",
            // BE-12..22 (REFRESH.1 wave 14)
            [12] = "src/SharedLibrary/Intelligence/Ecpe/V1/EcpePropagator.cs",
            [13] = "src/SharedLibrary/Intelligence/Mse/V1/MseEvaluator.cs",
            [14] = "src/SharedLibrary/Intelligence/Cee/V1/CeeStepper.cs",
            [15] = "src/SharedLibrary/Intelligence/Tsr/V1/TsrCompiler.cs",
            [16] = "src/SharedLibrary/Intelligence/MemSed/V1/MemSedEngine.cs",
            [17] = "src/SharedLibrary/Intelligence/Observer/V1/Evolution/LivedStateEvolutionEngine.cs",
            [18] = "src/SharedLibrary/Intelligence/Brf/V1/BrfKernel.cs",
            [19] = "src/SharedLibrary/Intelligence/Brf/V1/BrfProjector.cs",
            [20] = "src/SharedLibrary/Intelligence/Brf/V1/BrfActivationKernel.cs",
            [21] = "src/SharedLibrary/Intelligence/Brf/V1/BeautyKernel.cs",
            [22] = "src/SharedLibrary/Intelligence/Brf/V1/ResonanceKernel.cs",
        };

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

    // ─── G-BSE-1 (ungated): structural pins ─────────────────────────
    [Fact]
    public void G_BSE_1_pins()
    {
        EnvFlag.Should().Be("RUN_BE_SUBSTRATE_ENUMERATION_LOCK", Reason("env-flag-renamed"));
        Ns.Should().Be("be.substrate.enumeration.lock",          Reason("ns-renamed"));
        MinSubstrateLineFloor.Should().Be(50,                    Reason("line-floor-changed-without-audit"));
        ExpectedEnumeratedRowCount.Should().Be(22,               Reason("enumerated-count-changed-without-audit"));
        ExpectedSubstrate.Count.Should().Be(ExpectedEnumeratedRowCount,
            Reason("expected-substrate-map-count-drift"));
    }

    // ─── G-BSE-2 (ungated): enumerated ids cover ALL 22 BE rows (zero exclusions) ──
    [Fact]
    public void G_BSE_2_enumerated_ids_cover_all_22_be_rows()
    {
        ExpectedSubstrate.Keys.Should().Equal(
            new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22 },
            Reason("enumerated-id-set-drift"));
    }

    // ─── G-BSE-3: every pinned substrate path exists on disk ────────
    [Fact]
    public void G_BSE_3_every_pinned_substrate_path_exists_on_disk()
    {
        if (!Active) return;
        var root = RepoRoot();
        foreach (var (id, rel) in ExpectedSubstrate)
        {
            var abs = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
            File.Exists(abs).Should().BeTrue(
                Reason($"pinned-substrate-missing:BE-{id}:{rel}"));
        }
    }

    // ─── G-BSE-4: every pinned substrate file meets line-floor ──────
    [Fact]
    public void G_BSE_4_every_pinned_substrate_meets_line_floor()
    {
        if (!Active) return;
        var root = RepoRoot();
        foreach (var (id, rel) in ExpectedSubstrate)
        {
            var abs = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
            var lines = File.ReadAllLines(abs).Length;
            lines.Should().BeGreaterThanOrEqualTo(MinSubstrateLineFloor,
                Reason($"pinned-substrate-below-line-floor:BE-{id}:{rel}:lines={lines}:floor={MinSubstrateLineFloor}"));
        }
    }

    // ─── G-BSE-5: every enumerated row is PartiallyShipped in canonical manifest ──
    [Fact]
    public void G_BSE_5_every_enumerated_row_is_partially_shipped()
    {
        if (!Active) return;
        var m = CanonicalBeCoverageManifest.Mint(D, E, N);
        foreach (var (id, rel) in ExpectedSubstrate)
        {
            var row = m.Rows.SingleOrDefault(r => r.BeId == id);
            row.Should().NotBeNull(
                Reason($"manifest-row-missing:BE-{id}"));
            row!.ShipStatus.Should().Be(BeRowBinding.StatusPartiallyShipped,
                Reason($"enumerated-row-not-partial:BE-{id}:status={row.ShipStatus}:expected-substrate={rel}"));
        }
    }
}
