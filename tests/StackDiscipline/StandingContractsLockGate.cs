// Bharat Cinema OS — Standing-Contracts Lock Gate (NoIllusion + NES + Continuity)
//
// Pins three Film#1-ship-critical contract layers that ship today
// but had no dedicated zero-regression lock:
//
//   - NoIllusion (E33) — `cinema.contract.noillusion.v1`
//     / Ns `cinema.contract.noillusion`. Law-1 spine: every non-
//     slideshow output declares non-trivial real-performance kinds
//     across 5 axes (character motion / lipsync / env motion /
//     bgm / vfx). Forbidden kinds ("static", "talking-head",
//     "stock", "canned", "fake", "illusion" …) refused with
//     namespaced reasons. BGM kind MUST be adaptive-orchestrated;
//     VFX kind MUST be runtime-emergent. Slideshow uses sentinel.
//
//   - NES (E43) — `cinema.nes.energy.v1` / Ns `cinema.nes.energy`.
//     Continuous tension / mythology / symbolic-gravity accumulators;
//     ΔX = f(ENS axes) · IncrementScale; emergent scene triggers
//     when any axis crosses EmergenceThreshold (0.75).
//
//   - Continuity (E-L4) — `cinema.identity.continuity.v1`
//     + `cinema.identity.continuity.witness.v1` / Ns
//     `cinema.identity.continuity`. Two-receipt witness across
//     same (story, nativity) cell asserts all 3 identity axes match
//     (IdentityHash, VoiceDNA, AppearanceVector) — first failing
//     axis named in FailedAxis with namespaced reason.
//
// HONEST SCOPE (Law 18): contract layer only. The real cognition
// hooks (NES → emergent-scene scheduling into UPC, Continuity
// witness wired into per-shot lipsync/render gating, NoIllusion
// auto-enforcement at saga assembly) are downstream wiring work
// and remain partial.
//
// Env flag = "RUN_STANDING_CONTRACTS_LOCK".
// Reason-trace Ns = "cinema.standing-contracts.lock".

namespace StackDiscipline.StandingContracts;

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Cinematic3D;
using SharedLibrary.Intelligence.Continuity.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Nes.V1;
using SharedLibrary.Intelligence.NoIllusion.V1;
using Xunit;

public sealed class StandingContractsLockGate
{
    public const string Ns = "cinema.standing-contracts.lock";
    public const string EnvFlag = "RUN_STANDING_CONTRACTS_LOCK";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string StoryAxis = "T7KrishnaArjunaMythology";
    private const string NativityAxis = "N13Sanskrit";

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    private static EnsEmotionalTensor Tensor(
        double tension = 0.5, double divinity = 0.5, double grief = 0.5, double intimacy = 0.5,
        double awe = 0.5, double fear = 0.5, double hope = 0.5, double warPressure = 0.5,
        string beatId = "beat_sc_lock") =>
        EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble(
                beatId, tension, divinity, grief, intimacy, awe, fear, hope, warPressure),
            D, E, N);

    // -------------------- G-SC-1 : schema tags ---------------------
    [Fact]
    public void G_SC_1_schema_tags_locked_verbatim()
    {
        if (!Active) return;
        NoIllusionContractReceipt.SchemaTag.Should().Be("cinema.contract.noillusion.v1");
        NesEnergyReceipt.SchemaTag.Should().Be("cinema.nes.energy.v1");
        IdentityContinuityReceipt.SchemaTag.Should().Be("cinema.identity.continuity.v1");
        IdentityContinuityWitnessReceipt.SchemaTag.Should().Be("cinema.identity.continuity.witness.v1");
    }

    // -------------------- G-SC-2 : namespaces ----------------------
    [Fact]
    public void G_SC_2_reason_namespaces_locked_verbatim()
    {
        if (!Active) return;
        NoIllusionContractSigner.Ns.Should().Be("cinema.contract.noillusion");
        NesEnergySigner.Ns.Should().Be("cinema.nes.energy");
        IdentityContinuityWitness.Ns.Should().Be("cinema.identity.continuity");
    }

    // -------------------- G-SC-3 : NoIllusion slideshow exempt -----
    [Fact]
    public void G_SC_3_noillusion_slideshow_is_exempt_sentinel()
    {
        if (!Active) return;
        var r = NoIllusionContractSigner.Sign(
            NoIllusionContractSigner.Assemble(
                PerformanceContractTag.Slideshow,
                characterMotionKind: "ignored", lipsyncKind: "ignored",
                environmentMotionKind: "ignored", bgmKind: "ignored", vfxKind: "ignored"),
            D, E, N);
        NoIllusionContractSigner.Verify(r, E, N).Should().BeTrue();
        r.ContractTag.Should().Be(PerformanceContractTag.Slideshow);
        r.CharacterMotionKind.Should().Be(NoIllusionContractReceipt.SlideshowSentinel);
        r.LipsyncKind.Should().Be(NoIllusionContractReceipt.SlideshowSentinel);
        r.EnvironmentMotionKind.Should().Be(NoIllusionContractReceipt.SlideshowSentinel);
        r.BgmKind.Should().Be(NoIllusionContractReceipt.SlideshowSentinel);
        r.VfxKind.Should().Be(NoIllusionContractReceipt.SlideshowSentinel);
    }

    // -------------------- G-SC-4 : NoIllusion real-performance OK --
    [Fact]
    public void G_SC_4_noillusion_real_performance_happy_path_signs_and_verifies()
    {
        if (!Active) return;
        var r = NoIllusionContractSigner.Sign(
            NoIllusionContractSigner.Assemble(
                PerformanceContractTag.RealPerformance,
                characterMotionKind: "blendshape-driven",
                lipsyncKind: "phoneme-aligned",
                environmentMotionKind: "geometry-nodes",
                bgmKind: NoIllusionContractReceipt.BgmKindAdaptiveOrchestrated,
                vfxKind: NoIllusionContractReceipt.VfxKindRuntimeEmergent),
            D, E, N);
        NoIllusionContractSigner.Verify(r, E, N).Should().BeTrue();
        r.ContractHashBlake2b.Should().NotBeNullOrEmpty();
    }

    // -------------------- G-SC-5 : NoIllusion forbidden kinds ------
    [Fact]
    public void G_SC_5_noillusion_forbidden_kinds_refused_with_namespaced_reasons()
    {
        if (!Active) return;
        // The Law-1 spine: every "illusion family" string must be rejected.
        var forbidden = new[] { "", "static", "none", "still", "talking-head", "stock", "library", "canned", "fake", "illusion" };
        foreach (var bad in forbidden)
        {
            FluentActions.Invoking(() => NoIllusionContractSigner.Assemble(
                PerformanceContractTag.RealPerformance,
                characterMotionKind: bad,
                lipsyncKind: "phoneme-aligned",
                environmentMotionKind: "geometry-nodes",
                bgmKind: NoIllusionContractReceipt.BgmKindAdaptiveOrchestrated,
                vfxKind: NoIllusionContractReceipt.VfxKindRuntimeEmergent))
                .Should().Throw<InvalidOperationException>()
                .WithMessage("*cinema.contract.noillusion*character-motion-kind-*");
        }
        // BGM kind must be exactly adaptive-orchestrated.
        FluentActions.Invoking(() => NoIllusionContractSigner.Assemble(
            PerformanceContractTag.RealPerformance,
            "blendshape-driven", "phoneme-aligned", "geometry-nodes",
            bgmKind: "stock-loop", vfxKind: NoIllusionContractReceipt.VfxKindRuntimeEmergent))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*cinema.contract.noillusion*bgm-kind-not-adaptive-orchestrated*");
        // VFX kind must be exactly runtime-emergent.
        FluentActions.Invoking(() => NoIllusionContractSigner.Assemble(
            PerformanceContractTag.RealPerformance,
            "blendshape-driven", "phoneme-aligned", "geometry-nodes",
            bgmKind: NoIllusionContractReceipt.BgmKindAdaptiveOrchestrated, vfxKind: "post-comp"))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*cinema.contract.noillusion*vfx-kind-not-runtime-emergent*");
    }

    // -------------------- G-SC-6 : NoIllusion tamper breaks verify -
    [Fact]
    public void G_SC_6_noillusion_tamper_on_any_axis_breaks_verify()
    {
        if (!Active) return;
        var r = NoIllusionContractSigner.Sign(
            NoIllusionContractSigner.Assemble(
                PerformanceContractTag.RealPerformance,
                "blendshape-driven", "phoneme-aligned", "geometry-nodes",
                NoIllusionContractReceipt.BgmKindAdaptiveOrchestrated,
                NoIllusionContractReceipt.VfxKindRuntimeEmergent), D, E, N);
        NoIllusionContractSigner.Verify(r with { ContractTag = PerformanceContractTag.Slideshow }, E, N).Should().BeFalse();
        NoIllusionContractSigner.Verify(r with { CharacterMotionKind = "puppet" }, E, N).Should().BeFalse();
        NoIllusionContractSigner.Verify(r with { LipsyncKind = "stock" }, E, N).Should().BeFalse();
        NoIllusionContractSigner.Verify(r with { BgmKind = "stock-loop" }, E, N).Should().BeFalse();
        NoIllusionContractSigner.Verify(r with { VfxKind = "post-comp" }, E, N).Should().BeFalse();
    }

    // -------------------- G-SC-7 : NES happy path ------------------
    [Fact]
    public void G_SC_7_nes_assemble_sign_verify_roundtrip()
    {
        if (!Active) return;
        var t = Tensor(tension: 0.6, fear: 0.5, warPressure: 0.4, divinity: 0.7, awe: 0.6);
        var r = NesEnergySigner.Sign(
            NesEnergySigner.Assemble(t, StoryAxis, NativityAxis,
                tensionPrior: 0.20, mythologyPrior: 0.20, symbolicGravityPrior: 0.20),
            D, E, N);
        NesEnergySigner.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(NesEnergyReceipt.SchemaTag);
        r.SourceTensorHashBlake2b.Should().Be(t.TensorHashBlake2b);
        r.EnergyHashBlake2b.Should().NotBeNullOrEmpty();

        // Each increment must equal Increments(t) under the public kernel.
        var (dT, dM, dS) = NesEnergySigner.Increments(t);
        r.TensionIncrement.Should().BeApproximately(dT, 1e-12);
        r.MythologyIncrement.Should().BeApproximately(dM, 1e-12);
        r.SymbolicGravityIncrement.Should().BeApproximately(dS, 1e-12);
    }

    // -------------------- G-SC-8 : NES emergence threshold ---------
    [Fact]
    public void G_SC_8_nes_emergence_threshold_triggers_only_when_prior_crosses()
    {
        if (!Active) return;
        // Saturated tensor → max-positive increments.
        var hot = Tensor(beatId: "beat_hot",
            tension: 1.0, fear: 1.0, warPressure: 1.0,
            divinity: 1.0, awe: 1.0, grief: 1.0, intimacy: 1.0, hope: 1.0);

        // Prior just below threshold → posterior must cross.
        var crosser = NesEnergySigner.Assemble(hot, StoryAxis, NativityAxis,
            tensionPrior: NesEnergyReceipt.EmergenceThreshold - 0.05,
            mythologyPrior: NesEnergyReceipt.EmergenceThreshold - 0.05,
            symbolicGravityPrior: NesEnergyReceipt.EmergenceThreshold - 0.05);
        crosser.TensionThresholdCrossed.Should().BeTrue();
        crosser.MythologyThresholdCrossed.Should().BeTrue();
        crosser.SymbolicGravityThresholdCrossed.Should().BeTrue();
        crosser.EmergentSceneTriggered.Should().BeTrue();

        // Prior already above threshold → not a NEW crossing.
        var already = NesEnergySigner.Assemble(hot, StoryAxis, NativityAxis,
            tensionPrior: 0.90, mythologyPrior: 0.90, symbolicGravityPrior: 0.90);
        already.TensionThresholdCrossed.Should().BeFalse();
        already.MythologyThresholdCrossed.Should().BeFalse();
        already.SymbolicGravityThresholdCrossed.Should().BeFalse();
        already.EmergentSceneTriggered.Should().BeFalse();

        // Calm tensor + low prior → no emergence.
        var calm = Tensor(beatId: "beat_calm",
            tension: 0.05, fear: 0.05, warPressure: 0.05,
            divinity: 0.05, awe: 0.05, grief: 0.05, intimacy: 0.05, hope: 0.05);
        var quiet = NesEnergySigner.Assemble(calm, StoryAxis, NativityAxis,
            tensionPrior: 0.10, mythologyPrior: 0.10, symbolicGravityPrior: 0.10);
        quiet.EmergentSceneTriggered.Should().BeFalse();
    }

    // -------------------- G-SC-9 : NES tamper + replay -------------
    [Fact]
    public void G_SC_9_nes_tamper_breaks_verify_and_replay_is_byte_identical()
    {
        if (!Active) return;
        var t1 = Tensor(beatId: "beat_replay", tension: 0.4, divinity: 0.6);
        var t2 = Tensor(beatId: "beat_replay", tension: 0.4, divinity: 0.6);
        t1.TensorHashBlake2b.Should().Be(t2.TensorHashBlake2b);

        var r1 = NesEnergySigner.Sign(NesEnergySigner.Assemble(t1, StoryAxis, NativityAxis, 0.3, 0.3, 0.3), D, E, N);
        var r2 = NesEnergySigner.Sign(NesEnergySigner.Assemble(t2, StoryAxis, NativityAxis, 0.3, 0.3, 0.3), D, E, N);
        r1.EnergyHashBlake2b.Should().Be(r2.EnergyHashBlake2b);
        r1.SignatureHex.Should().Be(r2.SignatureHex);

        // Tamper on any axis breaks verify.
        NesEnergySigner.Verify(r1 with { TensionPosterior = r1.TensionPosterior + 0.01 }, E, N).Should().BeFalse();
        NesEnergySigner.Verify(r1 with { EmergentSceneTriggered = !r1.EmergentSceneTriggered }, E, N).Should().BeFalse();
        NesEnergySigner.Verify(r1 with { MythologyThresholdCrossed = !r1.MythologyThresholdCrossed }, E, N).Should().BeFalse();
    }

    // -------------------- G-SC-10 : NES refuses unsigned tensor ----
    [Fact]
    public void G_SC_10_nes_refuses_unsigned_tensor_and_out_of_range_priors()
    {
        if (!Active) return;
        var unsigned = EnsEmotionalTensorSigner.Assemble("beat_x", 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);
        FluentActions.Invoking(() => NesEnergySigner.Assemble(unsigned, StoryAxis, NativityAxis, 0.5, 0.5, 0.5))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*cinema.nes.energy*source-tensor-unsigned*");

        var t = Tensor();
        FluentActions.Invoking(() => NesEnergySigner.Assemble(t, StoryAxis, NativityAxis, -0.01, 0.5, 0.5))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*cinema.nes.energy*tension-prior-out-of-range*");
        FluentActions.Invoking(() => NesEnergySigner.Assemble(t, StoryAxis, NativityAxis, 0.5, 1.01, 0.5))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*cinema.nes.energy*mythology-prior-out-of-range*");
    }

    // -------------------- G-SC-11 : Continuity witness pass --------
    [Fact]
    public void G_SC_11_continuity_witness_passes_on_identical_identity_across_beats()
    {
        if (!Active) return;
        var identity = CharacterIdentityRegistry.Resolve("narrator", "traditional");

        var a = IdentityContinuityWitness.SignReceipt(
            IdentityContinuityWitness.Snapshot("beat_A", StoryAxis, NativityAxis, identity), D, E, N);
        var b = IdentityContinuityWitness.SignReceipt(
            IdentityContinuityWitness.Snapshot("beat_B", StoryAxis, NativityAxis, identity), D, E, N);

        IdentityContinuityWitness.VerifyReceipt(a, E, N).Should().BeTrue();
        IdentityContinuityWitness.VerifyReceipt(b, E, N).Should().BeTrue();

        var w = IdentityContinuityWitness.Witness(a, b, D, E, N);
        IdentityContinuityWitness.VerifyWitness(w, E, N).Should().BeTrue();
        w.Schema.Should().Be(IdentityContinuityWitnessReceipt.SchemaTag);
        w.Pass.Should().BeTrue();
        w.FailedAxis.Should().Be(IdentityContinuityWitnessReceipt.AxisNone);
        w.Reason.Should().Contain("cinema.identity.continuity|continuous");
        w.CharacterId.Should().Be(identity.Id);
    }

    // -------------------- G-SC-12 : Continuity witness breaks ------
    [Fact]
    public void G_SC_12_continuity_witness_rejects_different_character_or_nativity()
    {
        if (!Active) return;
        var idNarrator = CharacterIdentityRegistry.Resolve("narrator", "traditional");
        var idScholar = CharacterIdentityRegistry.Resolve("scholar", "modern");

        var a = IdentityContinuityWitness.SignReceipt(
            IdentityContinuityWitness.Snapshot("beat_A", StoryAxis, NativityAxis, idNarrator), D, E, N);
        var b = IdentityContinuityWitness.SignReceipt(
            IdentityContinuityWitness.Snapshot("beat_B", StoryAxis, NativityAxis, idScholar), D, E, N);
        var wDiffChar = IdentityContinuityWitness.Witness(a, b, D, E, N);
        IdentityContinuityWitness.VerifyWitness(wDiffChar, E, N).Should().BeTrue();
        wDiffChar.Pass.Should().BeFalse();
        wDiffChar.FailedAxis.Should().NotBe(IdentityContinuityWitnessReceipt.AxisNone);
        wDiffChar.Reason.Should().Contain("cinema.identity.continuity|broken");

        // Same identity but different nativity → broken too.
        var c = IdentityContinuityWitness.SignReceipt(
            IdentityContinuityWitness.Snapshot("beat_C", StoryAxis, "N1Telugu", idNarrator), D, E, N);
        var wDiffNat = IdentityContinuityWitness.Witness(a, c, D, E, N);
        IdentityContinuityWitness.VerifyWitness(wDiffNat, E, N).Should().BeTrue();
        wDiffNat.Pass.Should().BeFalse();
    }

    // -------------------- G-SC-13 : Continuity safety guards -------
    [Fact]
    public void G_SC_13_continuity_refuses_unsigned_receipts_and_same_beat()
    {
        if (!Active) return;
        var identity = CharacterIdentityRegistry.Resolve("narrator", "traditional");
        var unsignedA = IdentityContinuityWitness.Snapshot("beat_A", StoryAxis, NativityAxis, identity);
        var signedA = IdentityContinuityWitness.SignReceipt(unsignedA, D, E, N);
        var signedB = IdentityContinuityWitness.SignReceipt(
            IdentityContinuityWitness.Snapshot("beat_B", StoryAxis, NativityAxis, identity), D, E, N);

        // Unsigned receipt refused.
        FluentActions.Invoking(() => IdentityContinuityWitness.Witness(unsignedA, signedB, D, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*cinema.identity.continuity*receipt-a-unsigned*");

        // Same-beat refused.
        FluentActions.Invoking(() => IdentityContinuityWitness.Witness(signedA, signedA, D, E, N))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*cinema.identity.continuity*beat-ids-equal*");

        // Tamper on signed receipt breaks witness verify.
        var tampered = signedA with { CharacterId = "narrator:modern" };
        IdentityContinuityWitness.VerifyReceipt(tampered, E, N).Should().BeFalse();
    }
}
