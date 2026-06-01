// Bharat Cinema OS · BE-row per-row content-witness token lock.
//
// Sister gate to AimClaimWitnessTokenLockGate (wave AIM-CLAIM-
// WITNESS-TOKEN.1, commit f12b4ed). The same falsifiability gap
// closed for the 12 PCDU AIM claims also existed for the 22
// BharatEngine rows enumerated in BeSubstrateEnumerationLockGate:
// path-exists + line-floor would survive a silent rename / gut /
// placeholder swap. This gate pins a per-row canonical witness
// token (the primary type-name the substrate file declares) and
// asserts the token appears in the file contents — 22 tokens, 22
// checks, 1:1 with the 22 BE-row substrate paths.
//
// 5 facts. 3 ungated structural pins + 2 IO facts gated on
// RUN_BE_SUBSTRATE_WITNESS_TOKEN_LOCK=1.
//
// Reason-trace Ns = "be.substrate.witness.token.lock".

namespace StackDiscipline.BeCoverage;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using Xunit;

public sealed class BeSubstrateWitnessTokenLockGate
{
    public const string Ns      = "be.substrate.witness.token.lock";
    public const string EnvFlag = "RUN_BE_SUBSTRATE_WITNESS_TOKEN_LOCK";

    /// <summary>
    /// Per-row canonical witness token: the primary type-name the
    /// pinned BE substrate file declares. If the file is silently
    /// renamed, gutted, or replaced by a placeholder of the same
    /// line count, this gate falsifies.
    /// </summary>
    public static readonly IReadOnlyList<(int beId, string witnessToken)> Witnesses =
        new[]
        {
            ( 1, "RarFilmBundleSigner"),
            ( 2, "BpfGate"),
            ( 3, "RasSamplePlanner"),
            ( 4, "BuUpscaler"),
            ( 5, "BalSolver"),
            ( 6, "KaranaVerbBaker"),
            ( 7, "CasShaderEvaluator"),
            ( 8, "TrgGate"),
            ( 9, "DeterministicWatchdog"),
            (10, "RagaCatalogueSigner"),
            (11, "CinematicComprehensionDigestSigner"),
            (12, "EcpePropagator"),
            (13, "MseEvaluator"),
            (14, "CeeStepper"),
            (15, "TsrCompiler"),
            (16, "MemSedSedimenter"),
            (17, "LivedStateEvolutionEngine"),
            (18, "BrfKernel"),
            (19, "BrfProjector"),
            (20, "BrfActivationKernel"),
            (21, "BeautyKernel"),
            (22, "BrfResonanceLinkSigner"),
        };

    public const int ExpectedRowCount = 22;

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

    // ─── G-BSWT-1 (ungated): structural pins ────────────────────────
    [Fact]
    public void G_BSWT_1_pins()
    {
        EnvFlag.Should().Be("RUN_BE_SUBSTRATE_WITNESS_TOKEN_LOCK", Reason("env-flag-renamed"));
        Ns.Should().Be("be.substrate.witness.token.lock",         Reason("ns-renamed"));
        ExpectedRowCount.Should().Be(22,                          Reason("row-count-drift"));
        Witnesses.Count.Should().Be(ExpectedRowCount,             Reason("witness-list-count-drift"));
    }

    // ─── G-BSWT-2 (ungated): row ids cover 1..22 in order ───────────
    [Fact]
    public void G_BSWT_2_row_ids_cover_1_through_22_in_order()
    {
        Witnesses.Select(w => w.beId).Should().Equal(
            Enumerable.Range(1, ExpectedRowCount),
            Reason("row-id-sequence-drift"));
    }

    // ─── G-BSWT-3 (ungated): substrate paths align with enumeration gate ──
    [Fact]
    public void G_BSWT_3_be_id_set_aligns_with_enumeration_gate()
    {
        BeSubstrateEnumerationLockGate.ExpectedSubstrate.Keys.Should().Equal(
            Witnesses.Select(w => w.beId),
            Reason("witness-row-set-drift-from-enumeration"));
    }

    // ─── G-BSWT-4: every row's witness token appears in its substrate file ──
    [Fact]
    public void G_BSWT_4_every_witness_token_appears_in_its_substrate_file()
    {
        if (!Active) return;
        var root = RepoRoot();
        foreach (var (beId, token) in Witnesses)
        {
            var rel = BeSubstrateEnumerationLockGate.ExpectedSubstrate[beId];
            var abs = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
            File.Exists(abs).Should().BeTrue(
                Reason($"substrate-missing:BE-{beId}:{rel}"));
            var content = File.ReadAllText(abs);
            content.Should().Contain(token,
                Reason($"witness-token-absent:BE-{beId}:{rel}:token={token}"));
        }
    }

    // ─── G-BSWT-5: witness tokens are distinct per row (1:1 binding) ──
    [Fact]
    public void G_BSWT_5_witness_tokens_are_distinct_per_row()
    {
        if (!Active) return;
        var tokens = Witnesses.Select(w => w.witnessToken).ToList();
        tokens.Distinct(StringComparer.Ordinal).Count().Should().Be(tokens.Count,
            Reason("witness-token-duplicate-across-rows"));
    }
}
