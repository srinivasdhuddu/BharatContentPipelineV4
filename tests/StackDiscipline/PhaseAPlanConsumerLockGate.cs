// Bharat Cinema OS · Phase A · PerformancePlan Consumer Lock Gate.
//
// Closes Stream 2's last 15 % per AIM Law 4: render legs A1..A5
// must only receive inputs derived from a signed
// UpcPerformancePlanReceipt. This gate pins 12 falsifying contracts
// on the V6p shipment (sub-steps A.1..A.5):
//
//   G-PHA-1  : env + namespaces pinned across consumer, dispatch,
//              counterfactual, handoff, runner.
//   G-PHA-2  : RenderDispatchPlan signer sign+verify roundtrip green.
//   G-PHA-3  : CounterfactualRenderReceipt signer roundtrip green +
//              refuses chosen == counterfactual.
//   G-PHA-4  : consumer refuses null / unsigned plan with
//              namespaced reason.
//   G-PHA-5  : consumer refuses TAMPERED plan with reason exactly
//              "upc.plan.consumer|signature-invalid".
//   G-PHA-6  : consumer projection is deterministic — same signed
//              plan + same charter triple → byte-identical
//              RenderDispatchPlan.
//   G-PHA-7  : ProjectLeg incorporates plan hash — changing plan
//              hash changes every leg input hash.
//   G-PHA-8  : RunFromPlan produces a RenderHandoffReceipt whose
//              SourcePlanHashBlake2b exactly echoes the signed
//              plan's PlanHashBlake2b (chain auditability).
//   G-PHA-9  : RunFromPlan is deterministic across replays
//              (handoff & dispatch hashes identical).
//   G-PHA-10 : RunFromPlan refuses tampered canonical plan with
//              the consumer's signature-invalid reason.
//   G-PHA-11 : RenderHandoffSaga.ConsumePerformancePlan step
//              records PlanHashBlake2b + DispatchPlanHashBlake2b on
//              state and refuses tampered plans.
//   G-PHA-12 : Counterfactual is signed and recorded ONLY by hash
//              (no pixels) — Law-1 "no illusion" witness.
//
// Env flag: RUN_PHASE_A_PLAN_CONSUMER_LOCK=1.
// Reason-trace Ns: "phase-a.plan-consumer.lock".

namespace StackDiscipline.PhaseA;

using System;
using System.Numerics;
using System.Threading;
using FluentAssertions;
using OrchestratorService.Sagas;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Runtime.Smoke.V1;
using SharedLibrary.Intelligence.Upc.V1;
using SharedLibrary.Intelligence.Upc.V1.Consumer;
using SharedLibrary.Intelligence.Upc.V1.Dispatch;
using Xunit;

public sealed class PhaseAPlanConsumerLockGate
{
    public const string Ns      = "phase-a.plan-consumer.lock";
    public const string EnvFlag = "RUN_PHASE_A_PLAN_CONSUMER_LOCK";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string FixedUtcIso = "2026-05-04T12:00:00Z";
    private const string Beat        = "beat_phase_a_lock";
    private const string Beat2       = "beat_phase_a_lock_counterfactual";
    private const string Embodiment  = "embodiment_phase_a_lock";
    private const string RigHash     = "1111111111111111111111111111111111111111111111111111111111111111";
    private const string CameraHash  = "2222222222222222222222222222222222222222222222222222222222222222";
    private const string EnvHash     = "3333333333333333333333333333333333333333333333333333333333333333";
    private const string BgmHash     = "4444444444444444444444444444444444444444444444444444444444444444";
    private const string VfxHash     = "5555555555555555555555555555555555555555555555555555555555555555";
    private const string LipsyncHash = "6666666666666666666666666666666666666666666666666666666666666666";

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    private static EnsEmotionalTensor Tensor(string beatId, int seed) =>
        EnsEmotionalTensorSigner.Sign(EnsEmotionalTensorSigner.Sample(beatId, seed), D, E, N);

    private static UpcPerformancePlanReceipt SignedPlan(string beatId = Beat, int seed = 42) =>
        UpcPerformancePlanSigner.Sign(
            UpcPerformancePlanSigner.Assemble(
                storyNodeId: "node_phase_a", nativityLane: "N13Sanskrit",
                embodimentId: Embodiment, tensor: Tensor(beatId, seed),
                rigCurvesHashBlake2b: RigHash,
                cameraPathHashBlake2b: CameraHash,
                environmentHashBlake2b: EnvHash,
                bgmStemsHashBlake2b: BgmHash,
                vfxCuesHashBlake2b: VfxHash,
                lipsyncCurvesHashBlake2b: LipsyncHash),
            D, E, N);

    // ─── G-PHA-1 : namespaces + env pinned ────────────────────────────
    [Fact(DisplayName = "G-PHA-1 env flag + all Phase A namespaces pinned")]
    public void G_PHA_1_namespaces_pinned()
    {
        EnvFlag.Should().Be("RUN_PHASE_A_PLAN_CONSUMER_LOCK", $"{Ns}|env-flag-rename-forbidden");
        Ns.Should().Be("phase-a.plan-consumer.lock", $"{Ns}|ns-rename-forbidden");

        PerformancePlanConsumerService.Ns.Should().Be("upc.plan.consumer", $"{Ns}|consumer-ns-drift");
        RenderDispatchPlanSigner.Ns.Should().Be("cinema.upc.dispatch", $"{Ns}|dispatch-ns-drift");
        CounterfactualRenderReceiptSigner.Ns.Should().Be("cinema.upc.counterfactual", $"{Ns}|cf-ns-drift");
        RenderHandoffReceiptSigner.Ns.Should().Be("cinema.upc.handoff", $"{Ns}|handoff-ns-drift");
        PhaseAFromPlanRunner.Ns.Should().Be("cinema.upc.runner", $"{Ns}|runner-ns-drift");

        RenderDispatchPlan.SchemaTag.Should().Be("cinema.upc.dispatch.v1", $"{Ns}|dispatch-schema-drift");
        CounterfactualRenderReceipt.SchemaTag.Should().Be("cinema.upc.counterfactual.v1", $"{Ns}|cf-schema-drift");
        RenderHandoffReceipt.SchemaTag.Should().Be("cinema.upc.handoff.v1", $"{Ns}|handoff-schema-drift");
    }

    // ─── G-PHA-2 : dispatch signer roundtrip ──────────────────────────
    [Fact(DisplayName = "G-PHA-2 RenderDispatchPlan signer sign+verify green under charter triple")]
    public void G_PHA_2_dispatch_signer_roundtrip()
    {
        if (!Active) return;
        var plan = SignedPlan();
        var dispatch = PerformancePlanConsumerService.Consume(plan, D, E, N);
        RenderDispatchPlanSigner.Verify(dispatch, E, N).Should().BeTrue($"{Ns}|dispatch-verify-failed");
        dispatch.Schema.Should().Be(RenderDispatchPlan.SchemaTag);
        dispatch.DispatchHashBlake2b.Should().NotBeNullOrEmpty();
        dispatch.SignatureHex.Should().NotBeNullOrEmpty();
        dispatch.SourcePlanHashBlake2b.Should().Be(plan.PlanHashBlake2b, $"{Ns}|source-plan-hash-echo");
    }

    // ─── G-PHA-3 : counterfactual signer roundtrip + refusals ─────────
    [Fact(DisplayName = "G-PHA-3 Counterfactual signer roundtrip + refuses chosen == counterfactual")]
    public void G_PHA_3_counterfactual_signer()
    {
        if (!Active) return;
        var cf = CounterfactualRenderReceiptSigner.Sign(
            CounterfactualRenderReceiptSigner.Assemble(
                chosenPlanHashBlake2b: RigHash,
                counterfactualPlanHashBlake2b: EnvHash,
                rankingRationale: "ladder-rank-2",
                counterfactualScoreBp: 8500),
            D, E, N);
        CounterfactualRenderReceiptSigner.Verify(cf, E, N).Should().BeTrue($"{Ns}|cf-verify-failed");

        // refuses identical plans
        FluentActions.Invoking(() =>
            CounterfactualRenderReceiptSigner.Assemble(
                chosenPlanHashBlake2b: RigHash,
                counterfactualPlanHashBlake2b: RigHash,
                rankingRationale: "x", counterfactualScoreBp: 1))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*counterfactual-equals-chosen*", $"{Ns}|cf-must-differ");
    }

    // ─── G-PHA-4 : consumer refuses null/unsigned plan ────────────────
    [Fact(DisplayName = "G-PHA-4 consumer refuses null + unsigned plan with namespaced reason")]
    public void G_PHA_4_consumer_refuses_null_and_unsigned()
    {
        if (!Active) return;

        FluentActions.Invoking(() => PerformancePlanConsumerService.Consume(null!, D, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("upc.plan.consumer|plan-null", $"{Ns}|null-reason-drift");

        var unsigned = UpcPerformancePlanSigner.Assemble(
            "node", "N13Sanskrit", Embodiment, Tensor(Beat, 1),
            RigHash, CameraHash, EnvHash, BgmHash, VfxHash, LipsyncHash);
        FluentActions.Invoking(() => PerformancePlanConsumerService.Consume(unsigned, D, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("upc.plan.consumer|plan-unsigned", $"{Ns}|unsigned-reason-drift");
    }

    // ─── G-PHA-5 : tampered plan → signature-invalid reason ───────────
    [Fact(DisplayName = "G-PHA-5 tampered plan throws upc.plan.consumer|signature-invalid")]
    public void G_PHA_5_tampered_plan_signature_invalid()
    {
        if (!Active) return;
        var plan = SignedPlan();
        var tampered = plan with { StoryNodeId = "node_tampered" };
        FluentActions.Invoking(() => PerformancePlanConsumerService.Consume(tampered, D, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("upc.plan.consumer|signature-invalid", $"{Ns}|tamper-reason-exact-match");
    }

    // ─── G-PHA-6 : projection is deterministic ────────────────────────
    [Fact(DisplayName = "G-PHA-6 consumer projection is byte-identical across replays")]
    public void G_PHA_6_projection_deterministic()
    {
        if (!Active) return;
        var plan = SignedPlan();
        var a = PerformancePlanConsumerService.Consume(plan, D, E, N);
        var b = PerformancePlanConsumerService.Consume(plan, D, E, N);
        a.Should().BeEquivalentTo(b, $"{Ns}|projection-non-deterministic");
        a.DispatchHashBlake2b.Should().Be(b.DispatchHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    // ─── G-PHA-7 : ProjectLeg binds plan hash ─────────────────────────
    [Fact(DisplayName = "G-PHA-7 ProjectLeg output changes when plan hash changes")]
    public void G_PHA_7_project_leg_binds_plan_hash()
    {
        if (!Active) return;
        var legA = PerformancePlanConsumerService.ProjectLeg("A1.frames", RigHash, EnvHash);
        var legB = PerformancePlanConsumerService.ProjectLeg("A1.frames", BgmHash, EnvHash);
        legA.Should().NotBe(legB, $"{Ns}|leg-not-bound-to-plan-hash");

        // same inputs → same hash (determinism)
        PerformancePlanConsumerService.ProjectLeg("A1.frames", RigHash, EnvHash)
            .Should().Be(legA, $"{Ns}|leg-non-deterministic");
    }

    // ─── G-PHA-8 : handoff echoes source plan hash ────────────────────
    [Fact(DisplayName = "G-PHA-8 handoff receipt echoes signed plan's PlanHashBlake2b")]
    public void G_PHA_8_handoff_echoes_source_plan_hash()
    {
        if (!Active) return;
        var canonical    = SignedPlan(Beat,  42);
        var counterfact  = SignedPlan(Beat2, 99);
        var result = PhaseAFromPlanRunner.RunFromPlan(
            canonical, counterfact, FixedUtcIso, "ladder-rank-2", 8500, D, E, N);

        result.Handoff.SourcePlanHashBlake2b.Should().Be(canonical.PlanHashBlake2b,
            $"{Ns}|handoff-plan-hash-mismatch");
        result.Handoff.DispatchPlanHashBlake2b.Should().Be(result.Dispatch.DispatchHashBlake2b,
            $"{Ns}|handoff-dispatch-hash-mismatch");
        RenderHandoffReceiptSigner.Verify(result.Handoff, E, N).Should().BeTrue($"{Ns}|handoff-verify-failed");
    }

    // ─── G-PHA-9 : RunFromPlan replay-deterministic ───────────────────
    [Fact(DisplayName = "G-PHA-9 RunFromPlan is deterministic across replays")]
    public void G_PHA_9_run_from_plan_deterministic()
    {
        if (!Active) return;
        var canonical   = SignedPlan(Beat,  42);
        var counterfact = SignedPlan(Beat2, 99);
        var a = PhaseAFromPlanRunner.RunFromPlan(canonical, counterfact, FixedUtcIso, "r2", 8500, D, E, N);
        var b = PhaseAFromPlanRunner.RunFromPlan(canonical, counterfact, FixedUtcIso, "r2", 8500, D, E, N);
        a.Dispatch.DispatchHashBlake2b.Should().Be(b.Dispatch.DispatchHashBlake2b, $"{Ns}|dispatch-non-deterministic");
        a.Handoff.HandoffHashBlake2b.Should().Be(b.Handoff.HandoffHashBlake2b, $"{Ns}|handoff-non-deterministic");
        a.Counterfactual.CounterfactualHashBlake2b.Should().Be(b.Counterfactual.CounterfactualHashBlake2b, $"{Ns}|cf-non-deterministic");
    }

    // ─── G-PHA-10 : runner refuses tampered canonical plan ────────────
    [Fact(DisplayName = "G-PHA-10 RunFromPlan refuses tampered canonical plan with consumer reason")]
    public void G_PHA_10_runner_refuses_tampered()
    {
        if (!Active) return;
        var canonical   = SignedPlan(Beat,  42);
        var counterfact = SignedPlan(Beat2, 99);
        var tampered    = canonical with { StoryNodeId = "node_tampered" };
        FluentActions.Invoking(() =>
            PhaseAFromPlanRunner.RunFromPlan(tampered, counterfact, FixedUtcIso, "r2", 8500, D, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("upc.plan.consumer|signature-invalid", $"{Ns}|runner-tamper-reason");
    }

    // ─── G-PHA-11 : saga ConsumePerformancePlan step contract ─────────
    [Fact(DisplayName = "G-PHA-11 RenderHandoffSaga ConsumePerformancePlan step records hashes + refuses tamper")]
    public void G_PHA_11_saga_consume_step()
    {
        if (!Active) return;
        var saga = new RenderHandoffSaga();
        var state = new RenderHandoffState { JobId = Guid.NewGuid(), AssetsReady = true };
        var plan = SignedPlan();

        var trigger = new ConsumePerformancePlanTrigger(plan, D, E, N);
        var stepped = saga.StepAsync(state, trigger, CancellationToken.None).GetAwaiter().GetResult();

        stepped.NextState.PlanConsumed.Should().BeTrue($"{Ns}|saga-plan-not-consumed");
        stepped.NextState.PlanHashBlake2b.Should().Be(plan.PlanHashBlake2b, $"{Ns}|saga-plan-hash-not-recorded");
        stepped.NextState.DispatchPlanHashBlake2b.Should().NotBeNullOrEmpty($"{Ns}|saga-dispatch-hash-not-recorded");

        // Tampered plan → saga step throws.
        var tampered = plan with { StoryNodeId = "node_tampered_saga" };
        var badTrigger = new ConsumePerformancePlanTrigger(tampered, D, E, N);
        FluentActions.Invoking(() =>
                saga.StepAsync(state, badTrigger, CancellationToken.None).GetAwaiter().GetResult())
            .Should().Throw<InvalidOperationException>()
            .WithMessage("upc.plan.consumer|signature-invalid", $"{Ns}|saga-tamper-reason");
    }

    // ─── G-PHA-12 : counterfactual is hash-only (no pixels) ───────────
    [Fact(DisplayName = "G-PHA-12 Counterfactual receipt is hash-only — no pixels, no bundle")]
    public void G_PHA_12_counterfactual_hash_only()
    {
        if (!Active) return;
        var canonical   = SignedPlan(Beat,  42);
        var counterfact = SignedPlan(Beat2, 99);
        var result = PhaseAFromPlanRunner.RunFromPlan(
            canonical, counterfact, FixedUtcIso, "ladder-rank-2", 8500, D, E, N);

        // counterfactual is signed
        CounterfactualRenderReceiptSigner.Verify(result.Counterfactual, E, N).Should().BeTrue(
            $"{Ns}|cf-verify-failed");
        // counterfactual binds both plan hashes
        result.Counterfactual.ChosenPlanHashBlake2b.Should().Be(canonical.PlanHashBlake2b,
            $"{Ns}|cf-chosen-plan-mismatch");
        result.Counterfactual.CounterfactualPlanHashBlake2b.Should().Be(counterfact.PlanHashBlake2b,
            $"{Ns}|cf-alt-plan-mismatch");
        // The receipt's record type itself has NO pixel/byte/frame
        // field — pinning the public surface guarantees no future
        // commit can add one without turning this test red.
        var props = typeof(CounterfactualRenderReceipt).GetProperties();
        foreach (var p in props)
        {
            p.Name.ToLowerInvariant().Should().NotContain("bytes",  $"{Ns}|cf-must-not-carry-bytes");
            p.Name.ToLowerInvariant().Should().NotContain("frame",  $"{Ns}|cf-must-not-carry-frames");
            p.Name.ToLowerInvariant().Should().NotContain("pixel",  $"{Ns}|cf-must-not-carry-pixels");
            p.Name.ToLowerInvariant().Should().NotContain("video",  $"{Ns}|cf-must-not-carry-video");
        }
    }
}
