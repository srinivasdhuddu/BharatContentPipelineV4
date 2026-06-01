// Bharat Cinema OS · PCDU AIM-claim per-claim content-witness lock.
//
// Closes the N31.5 SCHEDULED row from
// src/MyBrotherMemory/TASK_INDEX_2026_05_31.md:
//   TASK_STREAM_10_PCDU_AIM_LEDGER.md (🟡 OPEN-PARTIAL):
//   "owed: PCDU CLAIM-01..12 1:1 binding to specific substrate
//    paths so each claim has a falsifiable on-disk witness.
//    SCHEDULED-N31.5 this delegation window."
//
// Pre-existing AimSubstratePathLockGate (G-ASP-1..5) already asserts
// each pinned substrate path EXISTS, meets the 15-line floor, and
// is distinct across claims. AimGatePresenceLockGate asserts the
// matching SD gate CLASS exists. AimStatusHonestyLockGate asserts
// the status enum. What was still missing: a 1:1 token-binding so
// that if a substrate file is silently renamed, gutted, or replaced
// with a placeholder of the same line count, the gate still fails
// because the per-claim witness token is gone.
//
// This gate pins a per-claim canonical witness token (the primary
// type name the substrate file declares) and asserts the file
// contents contain that token. Twelve tokens, twelve checks, 1:1
// with the twelve PCDU AIM claims in
// BharatCinemaOSAIM/19_PCDU_AIM_LEDGER.md.
//
// 5 facts. 3 ungated structural pins + 2 IO facts gated on
// RUN_AIM_CLAIM_WITNESS_TOKEN_LOCK=1.
//
// Reason-trace Ns = "aim.claim.witness.token.lock".

namespace StackDiscipline.Aim;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FluentAssertions;
using SharedLibrary.Intelligence.Pcdu.V1;
using Xunit;

public sealed class AimClaimWitnessTokenLockGate
{
    public const string Ns      = "aim.claim.witness.token.lock";
    public const string EnvFlag = "RUN_AIM_CLAIM_WITNESS_TOKEN_LOCK";

    /// <summary>
    /// Per-claim canonical witness token: the primary type name (or
    /// stable family substring) the pinned substrate file declares.
    /// Token must appear in the substrate file's contents. If the
    /// file is silently renamed, gutted, or replaced by a placeholder
    /// of the same line count, this gate falsifies.
    /// </summary>
    public static readonly IReadOnlyList<(int claimId, string substrateRel, string witnessToken)> Witnesses =
        new[]
        {
            ( 1, "src/SharedLibrary/Intelligence/Pcdu/V1/PcduStore.cs",                                       "PcduStore"),
            ( 2, "src/SharedLibrary/Intelligence/AssetFactory/V1/AssetFactorySigner.cs",                      "AssetFactorySigner"),
            ( 3, "src/SharedLibrary/Intelligence/Lipsync/V1/LipsyncEngines.cs",                               "MultilingualLipsyncScheduleSigner"),
            ( 4, "src/SharedLibrary/Intelligence/Pperf/V1/WalkCycleKernel.cs",                                "WalkCycleKernel"),
            ( 5, "src/SharedLibrary/Intelligence/Pae/V1/Provenance/AssetManifestProvenance.cs",               "AssetManifestProvenance"),
            ( 6, "src/SharedLibrary/Intelligence/Render/V1/Tier/RenderTierPermission.cs",                     "RenderTierPermission"),
            ( 7, "src/SharedLibrary/Intelligence/Dca/V1/DcaAttentionSigner.cs",                               "DcaAttentionSigner"),
            ( 8, "src/SharedLibrary/Intelligence/Engagement/V1/EngagementKernel.cs",                          "EngagementKernel"),
            ( 9, "src/SharedLibrary/Intelligence/Bse/V1/Bank/BseInstrumentBankSigner.cs",                     "BseInstrumentBankSigner"),
            (10, "src/SharedLibrary/Intelligence/Cinema/V1/Reflection/ReflectiveCritic.cs",                   "ReflectiveCritic"),
            (11, "src/SharedLibrary/Intelligence/CharacterKit/V1/CharacterKitRecords.cs",                     "CharacterKit"),
            (12, "src/SharedLibrary/Intelligence/Poc30s/V1/Completion/Poc30sCompletionSigner.cs",             "Poc30sCompletionSigner"),
        };

    public const int ExpectedClaimCount = 12;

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

    // ─── G-ACWT-1 (ungated): structural pins ────────────────────────
    [Fact]
    public void G_ACWT_1_pins()
    {
        EnvFlag.Should().Be("RUN_AIM_CLAIM_WITNESS_TOKEN_LOCK", Reason("env-flag-renamed"));
        Ns.Should().Be("aim.claim.witness.token.lock",          Reason("ns-renamed"));
        ExpectedClaimCount.Should().Be(12,                      Reason("claim-count-drift"));
        Witnesses.Count.Should().Be(ExpectedClaimCount,         Reason("witness-list-count-drift"));
    }

    // ─── G-ACWT-2 (ungated): claim ids cover 1..12 in order ─────────
    [Fact]
    public void G_ACWT_2_claim_ids_cover_1_through_12_in_order()
    {
        Witnesses.Select(w => w.claimId).Should().Equal(
            Enumerable.Range(1, ExpectedClaimCount),
            Reason("claim-id-sequence-drift"));
    }

    // ─── G-ACWT-3 (ungated): substrate paths align with canonical manifest ──
    [Fact]
    public void G_ACWT_3_substrate_paths_align_with_canonical_manifest()
    {
        Witnesses.Select(w => w.substrateRel).Should().Equal(
            CanonicalAimClaimEvidenceManifest.ExpectedSubstratePaths,
            Reason("witness-substrate-paths-drift-from-canonical"));
    }

    // ─── G-ACWT-4: every claim's witness token appears in its substrate file ──
    [Fact]
    public void G_ACWT_4_every_witness_token_appears_in_its_substrate_file()
    {
        if (!Active) return;
        var root = RepoRoot();
        foreach (var (claimId, rel, token) in Witnesses)
        {
            var abs = Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
            File.Exists(abs).Should().BeTrue(
                Reason($"substrate-missing:claim-{claimId}:{rel}"));
            var content = File.ReadAllText(abs);
            content.Should().Contain(token,
                Reason($"witness-token-absent:claim-{claimId}:{rel}:token={token}"));
        }
    }

    // ─── G-ACWT-5: witness tokens are distinct per claim (1:1 binding) ──
    [Fact]
    public void G_ACWT_5_witness_tokens_are_distinct_per_claim()
    {
        if (!Active) return;
        var tokens = Witnesses.Select(w => w.witnessToken).ToList();
        tokens.Distinct(StringComparer.Ordinal).Count().Should().Be(tokens.Count,
            Reason("witness-token-duplicate-across-claims"));
    }
}
