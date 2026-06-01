// Bharat Cinema OS · Tier 2.9 · Cost receipt chain lock gate.
//
// 14 facts. 3 ungated structural pins (G-CRC-1/2/3). Rest gated on
// RUN_COST_RECEIPT_CHAIN_LOCK=1.
//
// Reason-trace Ns = "cinema.cost.receipt-chain.lock".

namespace StackDiscipline.CostReceiptChain;

using System;
using System.Collections.Generic;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cost.ReceiptChain.V1;
using Xunit;

public sealed class CostReceiptChainLockGate
{
    public const string Ns      = "cinema.cost.receipt-chain.lock";
    public const string EnvFlag = "RUN_COST_RECEIPT_CHAIN_LOCK";

    private static readonly BigInteger D = new(2753);
    private static readonly BigInteger E = new(17);
    private static readonly BigInteger N = new(3233);

    private const string JobId = "JOB-FIXED-2026-05-04";

    private static bool Active =>
        string.Equals(Environment.GetEnvironmentVariable(EnvFlag), "1", StringComparison.Ordinal);

    private static string Reason(string detail) => $"{Ns}/{detail}";

    private static CostEntry FixCost(string category, long microUsd)
        => new(category, "fixture-service", "calls", 1L, microUsd);

    private static List<ChainedStageReceipt> MintChain(string jobId = JobId)
    {
        var order = FilmBundleSigner.CanonicalStageOrder();
        var chain = new List<ChainedStageReceipt>(5);
        string prev = ChainedStageReceipt.GenesisPrevHash;
        for (int i = 0; i < order.Count; i++)
        {
            var (ord, name) = order[i];
            var r = FilmBundleSigner.MintStage(
                stageOrdinal:           ord,
                stageName:              name,
                jobId:                  jobId,
                stageId:                $"{name}-stage-id",
                seed:                   100L + i,
                kernelTraceId:          $"trace-{ord}",
                prevReceiptHashBlake2b: prev,
                stageOutputHashBlake2b: $"OUTPUT_HASH_FIX_{ord}_0000000000000000",
                cost:                   FixCost(name, (i + 1) * 1000L),
                d: D, eExp: E, n: N);
            chain.Add(r);
            prev = r.ReceiptHashBlake2b;
        }
        return chain;
    }

    // ── Ungated structural pins ──────────────────────────

    [Fact]
    public void G_CRC_1_chain_length_and_schema_tags_pinned()
    {
        ChainedStageReceipt.ChainLength.Should().Be(5, Reason("chain-length-drift"));
        ChainedStageReceipt.SchemaTag.Should().Be("cinema.cost.receipt-chain.stage.v1", Reason("stage-schema-drift"));
        FilmBundle.SchemaTag.Should().Be("cinema.cost.receipt-chain.bundle.v1", Reason("bundle-schema-drift"));
        CostEntry.SchemaTag.Should().Be("cinema.cost.receipt-chain.entry.v1", Reason("entry-schema-drift"));
    }

    [Fact]
    public void G_CRC_2_five_stage_constants_pinned()
    {
        ChainedStageReceipt.StagePlan   .Should().Be("plan",    Reason("plan-drift"));
        ChainedStageReceipt.StageCompose.Should().Be("compose", Reason("compose-drift"));
        ChainedStageReceipt.StageRender .Should().Be("render",  Reason("render-drift"));
        ChainedStageReceipt.StageScore  .Should().Be("score",   Reason("score-drift"));
        ChainedStageReceipt.StageReflect.Should().Be("reflect", Reason("reflect-drift"));
        ChainedStageReceipt.GenesisPrevHash.Should().Be("",     Reason("genesis-prev-drift"));
    }

    [Fact]
    public void G_CRC_3_signer_ns_pinned()
    {
        FilmBundleSigner.NsStage .Should().Be("cinema.cost.receipt-chain.stage",  Reason("stage-ns-drift"));
        FilmBundleSigner.NsBundle.Should().Be("cinema.cost.receipt-chain.bundle", Reason("bundle-ns-drift"));
        var order = FilmBundleSigner.CanonicalStageOrder();
        order.Count.Should().Be(5, Reason("canonical-order-not-five"));
    }

    // ── Env-gated facts ──────────────────────────────────

    [Fact]
    public void G_CRC_4_mint_then_verify_full_bundle_succeeds()
    {
        if (!Active) return;
        var chain = MintChain();
        var bundle = FilmBundleSigner.MintBundle(JobId, chain, D, E, N);
        FilmBundleSigner.VerifyBundle(bundle, E, N).Should().BeTrue(Reason("bundle-verify-rejected-fresh-mint"));
        bundle.CumulativeMicroUsd.Should().Be(1000 + 2000 + 3000 + 4000 + 5000,
            Reason("cumulative-usd-mismatch"));
    }

    [Fact]
    public void G_CRC_5_plan_genesis_prev_hash_enforced()
    {
        if (!Active) return;
        Action act = () => FilmBundleSigner.MintStage(
            stageOrdinal: ChainedStageReceipt.StageOrdinalPlan,
            stageName:    ChainedStageReceipt.StagePlan,
            jobId: JobId, stageId: "plan-id", seed: 1, kernelTraceId: "t",
            prevReceiptHashBlake2b: "NOT_EMPTY",
            stageOutputHashBlake2b: "OUT",
            cost: FixCost("plan", 1L),
            d: D, eExp: E, n: N);
        act.Should().Throw<InvalidOperationException>(Reason("plan-non-genesis-accepted"));
    }

    [Fact]
    public void G_CRC_6_non_plan_empty_prev_hash_rejected()
    {
        if (!Active) return;
        Action act = () => FilmBundleSigner.MintStage(
            stageOrdinal: ChainedStageReceipt.StageOrdinalCompose,
            stageName:    ChainedStageReceipt.StageCompose,
            jobId: JobId, stageId: "compose-id", seed: 2, kernelTraceId: "t",
            prevReceiptHashBlake2b: "",
            stageOutputHashBlake2b: "OUT",
            cost: FixCost("compose", 1L),
            d: D, eExp: E, n: N);
        act.Should().Throw<InvalidOperationException>(Reason("compose-genesis-accepted"));
    }

    [Fact]
    public void G_CRC_7_stage_name_mismatch_with_ordinal_rejected()
    {
        if (!Active) return;
        Action act = () => FilmBundleSigner.MintStage(
            stageOrdinal: ChainedStageReceipt.StageOrdinalRender,
            stageName:    ChainedStageReceipt.StageScore,    // wrong name for ordinal 3
            jobId: JobId, stageId: "x", seed: 0, kernelTraceId: "t",
            prevReceiptHashBlake2b: "PREV",
            stageOutputHashBlake2b: "OUT",
            cost: FixCost("x", 1L),
            d: D, eExp: E, n: N);
        act.Should().Throw<InvalidOperationException>(Reason("stage-name-ordinal-mismatch-accepted"));
    }

    [Fact]
    public void G_CRC_8_negative_cost_rejected()
    {
        if (!Active) return;
        Action act = () => FilmBundleSigner.MintStage(
            stageOrdinal: ChainedStageReceipt.StageOrdinalPlan,
            stageName:    ChainedStageReceipt.StagePlan,
            jobId: JobId, stageId: "plan-id", seed: 1, kernelTraceId: "t",
            prevReceiptHashBlake2b: ChainedStageReceipt.GenesisPrevHash,
            stageOutputHashBlake2b: "OUT",
            cost: new CostEntry("plan", "svc", "calls", -1, -1),
            d: D, eExp: E, n: N);
        act.Should().Throw<InvalidOperationException>(Reason("negative-cost-accepted"));
    }

    [Fact]
    public void G_CRC_9_bundle_with_out_of_order_chain_rejected()
    {
        if (!Active) return;
        var chain = MintChain();
        var swapped = new List<ChainedStageReceipt>(chain) { [1] = chain[2], [2] = chain[1] };
        Action act = () => FilmBundleSigner.MintBundle(JobId, swapped, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("out-of-order-bundle-accepted"));
    }

    [Fact]
    public void G_CRC_10_bundle_with_broken_prev_hash_rejected()
    {
        if (!Active) return;
        var chain = MintChain();
        chain[2] = chain[2] with { PrevReceiptHashBlake2b = "BROKEN_LINK" };
        Action act = () => FilmBundleSigner.MintBundle(JobId, chain, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("broken-prev-hash-accepted"));
    }

    [Fact]
    public void G_CRC_11_bundle_with_cross_job_receipts_rejected()
    {
        if (!Active) return;
        var chain = MintChain();
        chain[3] = chain[3] with { JobId = "OTHER_JOB" };
        Action act = () => FilmBundleSigner.MintBundle(JobId, chain, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("cross-job-bundle-accepted"));
    }

    [Fact]
    public void G_CRC_12_bundle_with_short_chain_rejected()
    {
        if (!Active) return;
        var chain = MintChain();
        chain.RemoveAt(4);
        Action act = () => FilmBundleSigner.MintBundle(JobId, chain, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("short-chain-accepted"));
    }

    [Fact]
    public void G_CRC_13_tamper_with_stage_cost_breaks_verify()
    {
        if (!Active) return;
        var chain = MintChain();
        var bundle = FilmBundleSigner.MintBundle(JobId, chain, D, E, N);
        var tamperedReceipts = new List<ChainedStageReceipt>(bundle.Receipts);
        tamperedReceipts[0] = tamperedReceipts[0] with { Cost = FixCost("plan", 99999L) };
        var tampered = bundle with { Receipts = tamperedReceipts };
        FilmBundleSigner.VerifyBundle(tampered, E, N).Should().BeFalse(Reason("cost-tamper-accepted"));
    }

    [Fact]
    public void G_CRC_14_stage_signature_tamper_rejected_by_bundle_mint()
    {
        if (!Active) return;
        var chain = MintChain();
        chain[2] = chain[2] with { SignatureHex = "DEADBEEF" };
        Action act = () => FilmBundleSigner.MintBundle(JobId, chain, D, E, N);
        act.Should().Throw<InvalidOperationException>(Reason("invalid-stage-sig-bundle-accepted"));
    }
}
