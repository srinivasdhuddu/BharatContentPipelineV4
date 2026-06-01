// Bharat Cinema OS · N3 · Counterfactual Plan Contract Lock Gate.
//
// Rung N3 of the pre-Film#1 innovation ladder. Locked plan at
// src/MyBrotherMemory/N3_LOCKED_PLAN_2026_05_24.md. Source: §6 of
// BharatCinemaOSAIM/10_INNOVATIONS_BEYOND_RESEARCH.md:
//
//   "Every PerformancePlan carries one signed counterfactual
//    branch... This is a contract field, not an optional debugging
//    feature."
//
// Twelve falsifying contracts G-N3-1..G-N3-12.
// Env: RUN_N3_LOCK=1. Reason-trace Ns: "n3.counterfactual.lock".
// Charter RSA triple: D=2753, E=17, N=3233.

namespace StackDiscipline.N3;

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Upc.V1;
using SharedLibrary.Intelligence.Upc.V1.Consumer;
using SharedLibrary.Intelligence.Upc.V1.Contract;
using SharedLibrary.Intelligence.Upc.V1.Dispatch;
using Xunit;

public sealed class CounterfactualContractLockGate
{
    public const string Ns      = "n3.counterfactual.lock";
    public const string EnvFlag = "RUN_N3_LOCK";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string Beat        = "beat_n3_lock";
    private const string Beat2       = "beat_n3_lock_cf";
    private const string Embodiment  = "embodiment_n3_lock";
    private const string Rationale   = "n3-ladder-rank-2";
    private const string RigHash     = "1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a1a";
    private const string CameraHash  = "2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b2b";
    private const string EnvHash     = "3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c3c";
    private const string BgmHash     = "4d4d4d4d4d4d4d4d4d4d4d4d4d4d4d4d4d4d4d4d4d4d4d4d4d4d4d4d4d4d4d4d";
    private const string VfxHash     = "5e5e5e5e5e5e5e5e5e5e5e5e5e5e5e5e5e5e5e5e5e5e5e5e5e5e5e5e5e5e5e5e";
    private const string LipsyncHash = "6f6f6f6f6f6f6f6f6f6f6f6f6f6f6f6f6f6f6f6f6f6f6f6f6f6f6f6f6f6f6f6f";

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    private static EnsEmotionalTensor Tensor(string beatId, int seed) =>
        EnsEmotionalTensorSigner.Sign(EnsEmotionalTensorSigner.Sample(beatId, seed), D, E, N);

    private static UpcPerformancePlanReceipt SignedPlan(string beatId = Beat, int seed = 42) =>
        UpcPerformancePlanSigner.Sign(
            UpcPerformancePlanSigner.Assemble(
                storyNodeId: "node_n3", nativityLane: "N13Sanskrit",
                embodimentId: Embodiment, tensor: Tensor(beatId, seed),
                rigCurvesHashBlake2b: RigHash,
                cameraPathHashBlake2b: CameraHash,
                environmentHashBlake2b: EnvHash,
                bgmStemsHashBlake2b: BgmHash,
                vfxCuesHashBlake2b: VfxHash,
                lipsyncCurvesHashBlake2b: LipsyncHash),
            D, E, N);

    private static CounterfactualRenderReceipt SignedCounterfactual(
        UpcPerformancePlanReceipt chosen,
        UpcPerformancePlanReceipt notTaken) =>
        CounterfactualRenderReceiptSigner.Sign(
            CounterfactualRenderReceiptSigner.Assemble(
                chosenPlanHashBlake2b:         chosen.PlanHashBlake2b,
                counterfactualPlanHashBlake2b: notTaken.PlanHashBlake2b,
                rankingRationale:              Rationale,
                counterfactualScoreBp:         8500),
            D, E, N);

    // ─── G-N3-1 : pins ────────────────────────────────────────────────
    [Fact(DisplayName = "G-N3-1 namespaces + schema tag + env flag pinned")]
    public void G_N3_1_pins()
    {
        EnvFlag.Should().Be("RUN_N3_LOCK", $"{Ns}|env-flag-rename-forbidden");
        Ns.Should().Be("n3.counterfactual.lock", $"{Ns}|ns-rename-forbidden");

        BoundPerformancePlan.SchemaTag.Should().Be("cinema.upc.plan.counterfactual.v1", $"{Ns}|bound-schema-drift");
        BoundPerformancePlanSigner.Ns.Should().Be("cinema.upc.plan.counterfactual", $"{Ns}|bound-signer-ns-drift");
        BoundPerformancePlanGate.Ns.Should().Be("cinema.upc.plan.counterfactual.gate", $"{Ns}|bound-gate-ns-drift");
    }

    // ─── G-N3-2 : Bind + Sign + Verify roundtrip ──────────────────────
    [Fact(DisplayName = "G-N3-2 BoundPerformancePlanSigner.Bind + Sign + Verify roundtrip green")]
    public void G_N3_2_bind_sign_verify_roundtrip()
    {
        if (!Active) return;
        var chosen = SignedPlan();
        var other  = SignedPlan(Beat2, seed: 7);
        var cf     = SignedCounterfactual(chosen, other);

        var bound = BoundPerformancePlanSigner.Sign(
            BoundPerformancePlanSigner.Bind(chosen, cf), D, E, N);

        bound.Schema.Should().Be(BoundPerformancePlan.SchemaTag);
        bound.BindingHashBlake2b.Should().NotBeNullOrEmpty();
        bound.SignatureHex.Should().NotBeNullOrEmpty();
        BoundPerformancePlanSigner.Verify(bound, E, N).Should().BeTrue($"{Ns}|bound-verify-failed");
    }

    // ─── G-N3-3 : binds plan hash byte-for-byte ───────────────────────
    [Fact(DisplayName = "G-N3-3 Bound binds plan hash byte-for-byte")]
    public void G_N3_3_binds_plan_hash()
    {
        if (!Active) return;
        var chosen = SignedPlan();
        var other  = SignedPlan(Beat2, 7);
        var bound  = BoundPerformancePlanSigner.Sign(
            BoundPerformancePlanSigner.Bind(chosen, SignedCounterfactual(chosen, other)), D, E, N);
        bound.PlanHashBlake2b.Should().Be(chosen.PlanHashBlake2b, $"{Ns}|plan-hash-not-bound");
    }

    // ─── G-N3-4 : binds counterfactual hash byte-for-byte ─────────────
    [Fact(DisplayName = "G-N3-4 Bound binds counterfactual hash byte-for-byte")]
    public void G_N3_4_binds_cf_hash()
    {
        if (!Active) return;
        var chosen = SignedPlan();
        var other  = SignedPlan(Beat2, 7);
        var cf     = SignedCounterfactual(chosen, other);
        var bound  = BoundPerformancePlanSigner.Sign(
            BoundPerformancePlanSigner.Bind(chosen, cf), D, E, N);
        bound.CounterfactualHashBlake2b.Should().Be(cf.CounterfactualHashBlake2b, $"{Ns}|cf-hash-not-bound");
    }

    // ─── G-N3-5 : Gate refuses plan signature invalid ─────────────────
    [Fact(DisplayName = "G-N3-5 Gate REFUSES tampered plan ('contract-violation')")]
    public void G_N3_5_gate_refuses_tampered_plan()
    {
        if (!Active) return;
        var chosen = SignedPlan();
        var other  = SignedPlan(Beat2, 7);
        var cf     = SignedCounterfactual(chosen, other);
        var tamperedPlan = chosen with { StoryNodeId = "tampered" };
        FluentActions.Invoking(() => BoundPerformancePlanGate.Validate(tamperedPlan, cf, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.upc.plan.counterfactual|contract-violation", $"{Ns}|wrong-refusal-reason");
    }

    // ─── G-N3-6 : Gate refuses counterfactual signature invalid ───────
    [Fact(DisplayName = "G-N3-6 Gate REFUSES tampered counterfactual ('contract-violation')")]
    public void G_N3_6_gate_refuses_tampered_cf()
    {
        if (!Active) return;
        var chosen = SignedPlan();
        var other  = SignedPlan(Beat2, 7);
        var cf     = SignedCounterfactual(chosen, other);
        var tamperedCf = cf with { RankingRationale = "tampered-rationale" };
        FluentActions.Invoking(() => BoundPerformancePlanGate.Validate(chosen, tamperedCf, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.upc.plan.counterfactual|contract-violation");
    }

    // ─── G-N3-7 : Gate refuses cf bound to a different plan ───────────
    [Fact(DisplayName = "G-N3-7 Gate REFUSES cf whose chosen-hash != plan hash ('contract-violation')")]
    public void G_N3_7_gate_refuses_unbound_cf()
    {
        if (!Active) return;
        var chosenA = SignedPlan(Beat, 42);
        var chosenB = SignedPlan(Beat2, 7);
        var other   = SignedPlan("beat_third", 99);
        // cf binds chosenB → road-not-taken=other. Now present
        // chosenA in place of chosenB → contract violation.
        var cfForB  = SignedCounterfactual(chosenB, other);
        FluentActions.Invoking(() => BoundPerformancePlanGate.Validate(chosenA, cfForB, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.upc.plan.counterfactual|contract-violation");
    }

    // ─── G-N3-8 : Gate refuses cf bound to itself ─────────────────────
    [Fact(DisplayName = "G-N3-8 Assemble REFUSES counterfactual==chosen (degenerate contract)")]
    public void G_N3_8_gate_refuses_self_cf()
    {
        if (!Active) return;
        var chosen = SignedPlan();
        // The CounterfactualRenderReceiptSigner already refuses this
        // at assemble time — degeneracy is structurally impossible.
        FluentActions.Invoking(() => CounterfactualRenderReceiptSigner.Assemble(
                chosenPlanHashBlake2b:         chosen.PlanHashBlake2b,
                counterfactualPlanHashBlake2b: chosen.PlanHashBlake2b,
                rankingRationale:              Rationale,
                counterfactualScoreBp:         100))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*counterfactual-equals-chosen*", $"{Ns}|degenerate-cf-must-refuse");
    }

    // ─── G-N3-9 : Determinism ─────────────────────────────────────────
    [Fact(DisplayName = "G-N3-9 Bound determinism — replay same (plan, cf) → byte-identical bound")]
    public void G_N3_9_determinism()
    {
        if (!Active) return;
        var chosen = SignedPlan();
        var other  = SignedPlan(Beat2, 7);
        var cf     = SignedCounterfactual(chosen, other);

        var a = BoundPerformancePlanSigner.Sign(BoundPerformancePlanSigner.Bind(chosen, cf), D, E, N);
        var b = BoundPerformancePlanSigner.Sign(BoundPerformancePlanSigner.Bind(chosen, cf), D, E, N);
        a.BindingHashBlake2b.Should().Be(b.BindingHashBlake2b, $"{Ns}|bound-hash-non-deterministic");
        a.SignatureHex.Should().Be(b.SignatureHex, $"{Ns}|bound-signature-non-deterministic");
    }

    // ─── G-N3-10 : Tamper breaks Verify ───────────────────────────────
    [Fact(DisplayName = "G-N3-10 Tampering bound record's PlanHashBlake2b breaks Verify")]
    public void G_N3_10_tamper_breaks_verify()
    {
        if (!Active) return;
        var chosen = SignedPlan();
        var other  = SignedPlan(Beat2, 7);
        var cf     = SignedCounterfactual(chosen, other);
        var bound  = BoundPerformancePlanSigner.Sign(
            BoundPerformancePlanSigner.Bind(chosen, cf), D, E, N);

        var tampered = bound with { PlanHashBlake2b = new string('0', bound.PlanHashBlake2b.Length) };
        BoundPerformancePlanSigner.Verify(tampered, E, N).Should().BeFalse($"{Ns}|tamper-must-break-verify");
    }

    // ─── G-N3-11 : ConsumeBound end-to-end + mismatch refused ─────────
    [Fact(DisplayName = "G-N3-11 ConsumeBound projects dispatch; bound→cf mismatch throws 'contract-violation'")]
    public void G_N3_11_consume_bound_end_to_end()
    {
        if (!Active) return;
        var chosen = SignedPlan();
        var other  = SignedPlan(Beat2, 7);
        var cf     = SignedCounterfactual(chosen, other);
        var bound  = BoundPerformancePlanSigner.Sign(
            BoundPerformancePlanSigner.Bind(chosen, cf), D, E, N);

        var dispatch = PerformancePlanConsumerService.ConsumeBound(bound, chosen, cf, D, E, N);
        dispatch.SourcePlanHashBlake2b.Should().Be(chosen.PlanHashBlake2b, $"{Ns}|dispatch-not-bound-to-plan");
        RenderDispatchPlanSigner.Verify(dispatch, E, N).Should().BeTrue();

        // Swap the in-band cf for a foreign one bound to a different
        // chosen plan → contract-violation.
        var third  = SignedPlan("beat_third", 99);
        var fourth = SignedPlan("beat_fourth", 100);
        var foreignCf = SignedCounterfactual(third, fourth);
        FluentActions.Invoking(() =>
                PerformancePlanConsumerService.ConsumeBound(bound, chosen, foreignCf, D, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.upc.plan.counterfactual|contract-violation", $"{Ns}|wrong-mismatch-reason");
    }

    // ─── G-N3-12 : Charter Rule 13 surveillance ───────────────────────
    [Fact(DisplayName = "G-N3-12 BoundPerformancePlan public surface contains no pixel/video/frame substrings")]
    public void G_N3_12_charter_rule_13()
    {
        var props = typeof(BoundPerformancePlan).GetProperties();
        foreach (var p in props)
        {
            var name = p.Name.ToLowerInvariant();
            name.Should().NotContain("pixel", $"{Ns}|forbidden-pixel-on-bound");
            name.Should().NotContain("video", $"{Ns}|forbidden-video-on-bound");
            name.Should().NotContain("frame", $"{Ns}|forbidden-frame-on-bound");
        }
    }
}
