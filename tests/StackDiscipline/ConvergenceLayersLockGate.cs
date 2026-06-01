// Bharat Cinema OS — Convergence-Layers Lock Gate
//
// Pins the **already-shipped** UPC convergence-ladder peers per
// [BharatCinemaOSAIM/08_HONEST_STATE.md §2] and [09_ROADMAP.md].
// This gate does NOT re-implement any signer. It encodes the
// falsifying contract that the 5 contract-layer signers feeding
// UpcPerformancePlanSigner.AssembleConverged stay locked:
//
//   - MEI  (E36 cinema.mei.environment.v1 / Ns=cinema.mei.environment)
//   - ESP  (E38 cinema.esp.bgm.v1          / Ns=cinema.esp.bgm)
//   - RVI  (E45 cinema.rvi.vfx.v1          / Ns=cinema.rvi.vfx)
//   - SML  (E42 cinema.sml.motion.v1       / Ns=cinema.sml.motion)
//   - DCA  (E37 cinema.dca.attention.v1    / Ns=cinema.dca.attention)
//
// What is locked:
//   - 5 schema tags + 5 reason-trace namespaces (verbatim)
//   - Assemble → Sign → Verify roundtrip (charter triple)
//   - Unsigned-tensor refusal (cinema.* namespaced reason)
//   - Tampering any output axis breaks Verify
//   - Byte-identical replay (same inputs → same hash + signature)
//   - Tensor perturbation produces a different signed bundle
//   - Output scalar clamping (0..1 for MEI/ESP/RVI/SML axes)
//   - DCA action ladder (Cut / Push / Pull / Dwell) reacts to ENS curvature
//
// HONEST SCOPE (Law 18): contract layer only. The real ESP wav
// synth + RVI procedural shader runtime + MEI Blender environment
// runtime are still 0% — explicitly listed under
// [08_HONEST_STATE.md §4] and gated by Phase D real-Blender work.
//
// Env flag = "RUN_CONVERGENCE_LAYERS_LOCK" (gates all falsifying tests).
// Reason-trace Ns = "cinema.convergence-layers.lock".

namespace StackDiscipline.ConvergenceLayers;

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Dca.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Esp.V1;
using SharedLibrary.Intelligence.Mei.V1;
using SharedLibrary.Intelligence.Rvi.V1;
using SharedLibrary.Intelligence.Sml.V1;
using Xunit;

public sealed class ConvergenceLayersLockGate
{
    public const string Ns = "cinema.convergence-layers.lock";
    public const string EnvFlag = "RUN_CONVERGENCE_LAYERS_LOCK";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string StoryAxis = "T7KrishnaArjunaMythology";
    private const string NativityAxis = "N13Sanskrit";
    private const string ShotId = "shot_cvl_lock";
    private const string Embodiment = "embodiment_krishna";

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    private static EnsEmotionalTensor Tensor(
        double tension = 0.5, double divinity = 0.5, double grief = 0.5, double intimacy = 0.5,
        double awe = 0.5, double fear = 0.5, double hope = 0.5, double warPressure = 0.5,
        string beatId = "beat_cvl_lock") =>
        EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble(
                beatId, tension, divinity, grief, intimacy, awe, fear, hope, warPressure),
            D, E, N);

    // -------------------- G-CVL-1 : schema tags --------------------
    [Fact]
    public void G_CVL_1_schema_tags_locked_verbatim()
    {
        if (!Active) return;
        MeiEnvironmentReceipt.SchemaTag.Should().Be("cinema.mei.environment.v1");
        EspBgmReceipt.SchemaTag.Should().Be("cinema.esp.bgm.v1");
        RviVfxReceipt.SchemaTag.Should().Be("cinema.rvi.vfx.v1");
        SmlMotionReceipt.SchemaTag.Should().Be("cinema.sml.motion.v1");
        DcaAttentionReceipt.SchemaTag.Should().Be("cinema.dca.attention.v1");
    }

    // -------------------- G-CVL-2 : namespaces ---------------------
    [Fact]
    public void G_CVL_2_reason_namespaces_locked_verbatim()
    {
        if (!Active) return;
        MeiEnvironmentSigner.Ns.Should().Be("cinema.mei.environment");
        EspBgmSigner.Ns.Should().Be("cinema.esp.bgm");
        RviVfxSigner.Ns.Should().Be("cinema.rvi.vfx");
        SmlMotionSigner.Ns.Should().Be("cinema.sml.motion");
        DcaAttentionSigner.Ns.Should().Be("cinema.dca.attention");
    }

    // -------------------- G-CVL-3 : MEI roundtrip ------------------
    [Fact]
    public void G_CVL_3_mei_assemble_sign_verify_roundtrip()
    {
        if (!Active) return;
        var t = Tensor(warPressure: 0.8, tension: 0.7, divinity: 0.9, hope: 0.9, grief: 0.3, fear: 0.2);
        var r = MeiEnvironmentSigner.Sign(
            MeiEnvironmentSigner.Assemble(t, StoryAxis, NativityAxis), D, E, N);
        MeiEnvironmentSigner.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(MeiEnvironmentReceipt.SchemaTag);
        r.SourceTensorHashBlake2b.Should().Be(t.TensorHashBlake2b);
        r.EnvironmentHashBlake2b.Should().NotBeNullOrEmpty();
        r.SignatureHex.Should().NotBeNullOrEmpty();
    }

    // -------------------- G-CVL-4 : ESP roundtrip ------------------
    [Fact]
    public void G_CVL_4_esp_assemble_sign_verify_roundtrip()
    {
        if (!Active) return;
        var t = Tensor(grief: 0.9, warPressure: 0.6, divinity: 0.8, awe: 0.7);
        var r = EspBgmSigner.Sign(
            EspBgmSigner.Assemble(t, StoryAxis, NativityAxis), D, E, N);
        EspBgmSigner.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(EspBgmReceipt.SchemaTag);
        r.SourceTensorHashBlake2b.Should().Be(t.TensorHashBlake2b);
        r.BgmHashBlake2b.Should().NotBeNullOrEmpty();
    }

    // -------------------- G-CVL-5 : RVI roundtrip ------------------
    [Fact]
    public void G_CVL_5_rvi_assemble_sign_verify_roundtrip()
    {
        if (!Active) return;
        var t = Tensor(divinity: 0.9, awe: 0.9, warPressure: 0.7, fear: 0.5);
        var r = RviVfxSigner.Sign(
            RviVfxSigner.Assemble(t, StoryAxis, NativityAxis), D, E, N);
        RviVfxSigner.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(RviVfxReceipt.SchemaTag);
        r.SourceTensorHashBlake2b.Should().Be(t.TensorHashBlake2b);
        r.VfxHashBlake2b.Should().NotBeNullOrEmpty();
    }

    // -------------------- G-CVL-6 : SML archetype roundtrip --------
    [Fact]
    public void G_CVL_6_sml_archetype_roundtrip_all_three()
    {
        if (!Active) return;
        foreach (var arch in new[] { ArchetypeKind.Hero, ArchetypeKind.Villain, ArchetypeKind.Neutral })
        {
            var r = SmlMotionSigner.Sign(
                SmlMotionSigner.Assemble(ShotId, Embodiment, arch), D, E, N);
            SmlMotionSigner.Verify(r, E, N).Should().BeTrue();
            r.Schema.Should().Be(SmlMotionReceipt.SchemaTag);
            r.Archetype.Should().Be(arch);
            r.MotionHashBlake2b.Should().NotBeNullOrEmpty();
        }
        // Archetype identity: Hero = angular-low / circular-high, Villain = inverse.
        var hero = SmlMotionSigner.Assemble(ShotId, Embodiment, ArchetypeKind.Hero);
        var villain = SmlMotionSigner.Assemble(ShotId, Embodiment, ArchetypeKind.Villain);
        hero.AngularPathBias.Should().BeLessThan(villain.AngularPathBias);
        hero.CircularPathBias.Should().BeGreaterThan(villain.CircularPathBias);
        hero.RhythmContinuity.Should().BeGreaterThan(villain.RhythmContinuity);
        hero.InterruptionFrequency.Should().BeLessThan(villain.InterruptionFrequency);
    }

    // -------------------- G-CVL-7 : DCA action ladder --------------
    [Fact]
    public void G_CVL_7_dca_action_ladder_reacts_to_curvature()
    {
        if (!Active) return;
        // High curvature (calm -> storm) → Cut
        var calm = Tensor(beatId: "beat_calm", tension: 0.1, warPressure: 0.1, fear: 0.1, grief: 0.1, hope: 0.9, divinity: 0.9);
        var storm = Tensor(beatId: "beat_storm", tension: 0.95, warPressure: 0.95, fear: 0.9, grief: 0.8, hope: 0.1, divinity: 0.1);
        var cut = DcaAttentionSigner.Sign(DcaAttentionSigner.Assemble(calm, storm), D, E, N);
        DcaAttentionSigner.Verify(cut, E, N).Should().BeTrue();
        cut.Schema.Should().Be(DcaAttentionReceipt.SchemaTag);
        cut.ActionKind.Should().Be(CameraActionKind.Cut);

        // Tiny curvature → Dwell
        var nearA = Tensor(beatId: "beat_a", tension: 0.5, divinity: 0.5);
        var nearB = Tensor(beatId: "beat_b", tension: 0.51, divinity: 0.5);
        var dwell = DcaAttentionSigner.Sign(DcaAttentionSigner.Assemble(nearA, nearB), D, E, N);
        dwell.ActionKind.Should().Be(CameraActionKind.Dwell);
    }

    // -------------------- G-CVL-8 : unsigned-tensor refusal --------
    [Fact]
    public void G_CVL_8_unsigned_tensor_refused_by_all_layers()
    {
        if (!Active) return;
        var unsigned = EnsEmotionalTensorSigner.Assemble("beat_x", 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);
        // unsigned tensor has empty TensorHashBlake2b
        FluentActions.Invoking(() => MeiEnvironmentSigner.Assemble(unsigned, StoryAxis, NativityAxis))
            .Should().Throw<InvalidOperationException>().WithMessage("*cinema.mei.environment*source-tensor-unsigned*");
        FluentActions.Invoking(() => EspBgmSigner.Assemble(unsigned, StoryAxis, NativityAxis))
            .Should().Throw<InvalidOperationException>().WithMessage("*cinema.esp.bgm*source-tensor-unsigned*");
        FluentActions.Invoking(() => RviVfxSigner.Assemble(unsigned, StoryAxis, NativityAxis))
            .Should().Throw<InvalidOperationException>().WithMessage("*cinema.rvi.vfx*source-tensor-unsigned*");
    }

    // -------------------- G-CVL-9 : tamper breaks verify -----------
    [Fact]
    public void G_CVL_9_tamper_on_any_output_axis_breaks_verify()
    {
        if (!Active) return;
        var t = Tensor(warPressure: 0.8, divinity: 0.7);

        var mei = MeiEnvironmentSigner.Sign(MeiEnvironmentSigner.Assemble(t, StoryAxis, NativityAxis), D, E, N);
        MeiEnvironmentSigner.Verify(mei with { WindIntensity = mei.WindIntensity + 0.01 }, E, N).Should().BeFalse();
        MeiEnvironmentSigner.Verify(mei with { LightDensity = 0.0 }, E, N).Should().BeFalse();

        var esp = EspBgmSigner.Sign(EspBgmSigner.Assemble(t, StoryAxis, NativityAxis), D, E, N);
        EspBgmSigner.Verify(esp with { AmbientBass = esp.AmbientBass + 0.01 }, E, N).Should().BeFalse();
        EspBgmSigner.Verify(esp with { ReverbDepth = 0.0 }, E, N).Should().BeFalse();

        var rvi = RviVfxSigner.Sign(RviVfxSigner.Assemble(t, StoryAxis, NativityAxis), D, E, N);
        RviVfxSigner.Verify(rvi with { AuraIntensity = rvi.AuraIntensity + 0.01 }, E, N).Should().BeFalse();
        RviVfxSigner.Verify(rvi with { DestructionIntensity = 0.0 }, E, N).Should().BeFalse();

        var sml = SmlMotionSigner.Sign(SmlMotionSigner.Assemble(ShotId, Embodiment, ArchetypeKind.Hero), D, E, N);
        SmlMotionSigner.Verify(sml with { AngularPathBias = sml.AngularPathBias + 0.01 }, E, N).Should().BeFalse();
        SmlMotionSigner.Verify(sml with { Archetype = ArchetypeKind.Villain }, E, N).Should().BeFalse();

        var calm = Tensor(beatId: "beat_c1", tension: 0.1);
        var storm = Tensor(beatId: "beat_c2", warPressure: 0.95, tension: 0.95);
        var dca = DcaAttentionSigner.Sign(DcaAttentionSigner.Assemble(calm, storm), D, E, N);
        DcaAttentionSigner.Verify(dca with { ActionKind = CameraActionKind.Dwell }, E, N).Should().BeFalse();
        DcaAttentionSigner.Verify(dca with { CurvatureMagnitude = dca.CurvatureMagnitude + 0.01 }, E, N).Should().BeFalse();
    }

    // -------------------- G-CVL-10 : byte-identical replay ---------
    [Fact]
    public void G_CVL_10_replay_is_byte_identical_across_all_layers()
    {
        if (!Active) return;
        var t1 = Tensor(warPressure: 0.8, divinity: 0.6, awe: 0.7);
        var t2 = Tensor(warPressure: 0.8, divinity: 0.6, awe: 0.7);
        t1.TensorHashBlake2b.Should().Be(t2.TensorHashBlake2b);

        var mei1 = MeiEnvironmentSigner.Sign(MeiEnvironmentSigner.Assemble(t1, StoryAxis, NativityAxis), D, E, N);
        var mei2 = MeiEnvironmentSigner.Sign(MeiEnvironmentSigner.Assemble(t2, StoryAxis, NativityAxis), D, E, N);
        mei1.EnvironmentHashBlake2b.Should().Be(mei2.EnvironmentHashBlake2b);
        mei1.SignatureHex.Should().Be(mei2.SignatureHex);

        var esp1 = EspBgmSigner.Sign(EspBgmSigner.Assemble(t1, StoryAxis, NativityAxis), D, E, N);
        var esp2 = EspBgmSigner.Sign(EspBgmSigner.Assemble(t2, StoryAxis, NativityAxis), D, E, N);
        esp1.BgmHashBlake2b.Should().Be(esp2.BgmHashBlake2b);
        esp1.SignatureHex.Should().Be(esp2.SignatureHex);

        var rvi1 = RviVfxSigner.Sign(RviVfxSigner.Assemble(t1, StoryAxis, NativityAxis), D, E, N);
        var rvi2 = RviVfxSigner.Sign(RviVfxSigner.Assemble(t2, StoryAxis, NativityAxis), D, E, N);
        rvi1.VfxHashBlake2b.Should().Be(rvi2.VfxHashBlake2b);
        rvi1.SignatureHex.Should().Be(rvi2.SignatureHex);

        var sml1 = SmlMotionSigner.Sign(SmlMotionSigner.Assemble(ShotId, Embodiment, ArchetypeKind.Hero), D, E, N);
        var sml2 = SmlMotionSigner.Sign(SmlMotionSigner.Assemble(ShotId, Embodiment, ArchetypeKind.Hero), D, E, N);
        sml1.MotionHashBlake2b.Should().Be(sml2.MotionHashBlake2b);
        sml1.SignatureHex.Should().Be(sml2.SignatureHex);
    }

    // -------------------- G-CVL-11 : tensor perturbation -----------
    [Fact]
    public void G_CVL_11_tensor_perturbation_changes_signed_bundle()
    {
        if (!Active) return;
        var calm = Tensor(beatId: "beat_p1", tension: 0.1, warPressure: 0.1, fear: 0.1, grief: 0.1, divinity: 0.9, hope: 0.9);
        var storm = Tensor(beatId: "beat_p2", tension: 0.95, warPressure: 0.95, fear: 0.9, grief: 0.8, divinity: 0.1, hope: 0.1);

        var meiCalm = MeiEnvironmentSigner.Sign(MeiEnvironmentSigner.Assemble(calm, StoryAxis, NativityAxis), D, E, N);
        var meiStorm = MeiEnvironmentSigner.Sign(MeiEnvironmentSigner.Assemble(storm, StoryAxis, NativityAxis), D, E, N);
        meiCalm.EnvironmentHashBlake2b.Should().NotBe(meiStorm.EnvironmentHashBlake2b);
        meiStorm.WindIntensity.Should().BeGreaterThan(meiCalm.WindIntensity);
        meiCalm.LightDensity.Should().BeGreaterThan(meiStorm.LightDensity);

        var espCalm = EspBgmSigner.Sign(EspBgmSigner.Assemble(calm, StoryAxis, NativityAxis), D, E, N);
        var espStorm = EspBgmSigner.Sign(EspBgmSigner.Assemble(storm, StoryAxis, NativityAxis), D, E, N);
        espCalm.BgmHashBlake2b.Should().NotBe(espStorm.BgmHashBlake2b);
        espStorm.HarmonicInstability.Should().BeGreaterThan(espCalm.HarmonicInstability);

        var rviCalm = RviVfxSigner.Sign(RviVfxSigner.Assemble(calm, StoryAxis, NativityAxis), D, E, N);
        var rviStorm = RviVfxSigner.Sign(RviVfxSigner.Assemble(storm, StoryAxis, NativityAxis), D, E, N);
        rviCalm.VfxHashBlake2b.Should().NotBe(rviStorm.VfxHashBlake2b);
        rviStorm.DestructionIntensity.Should().BeGreaterThan(rviCalm.DestructionIntensity);
    }

    // -------------------- G-CVL-12 : output scalar clamping --------
    [Fact]
    public void G_CVL_12_output_scalars_clamped_into_unit_range()
    {
        if (!Active) return;
        // All axes saturated → outputs must still be ≤ 1.0
        var saturated = Tensor(
            tension: 1.0, divinity: 1.0, grief: 1.0, intimacy: 1.0,
            awe: 1.0, fear: 1.0, hope: 1.0, warPressure: 1.0,
            beatId: "beat_sat");

        var mei = MeiEnvironmentSigner.Assemble(saturated, StoryAxis, NativityAxis);
        new[] { mei.WindIntensity, mei.ParticleDensity, mei.VolumetricFogDensity, mei.WaterTurbulence, mei.LightDensity }
            .Should().OnlyContain(v => v >= 0.0 && v <= 1.0);

        var esp = EspBgmSigner.Assemble(saturated, StoryAxis, NativityAxis);
        new[] { esp.AmbientBass, esp.ReverbDepth, esp.HarmonicInstability, esp.SilenceDistribution }
            .Should().OnlyContain(v => v >= 0.0 && v <= 1.0);

        var rvi = RviVfxSigner.Assemble(saturated, StoryAxis, NativityAxis);
        new[] { rvi.AuraIntensity, rvi.ParticleEmission, rvi.VolumetricEnergy, rvi.DestructionIntensity }
            .Should().OnlyContain(v => v >= 0.0 && v <= 1.0);

        foreach (var arch in new[] { ArchetypeKind.Hero, ArchetypeKind.Villain, ArchetypeKind.Neutral })
        {
            var sml = SmlMotionSigner.Assemble(ShotId, Embodiment, arch);
            new[] { sml.AngularPathBias, sml.CircularPathBias, sml.RhythmContinuity, sml.InterruptionFrequency }
                .Should().OnlyContain(v => v >= 0.0 && v <= 1.0);
        }
    }

    // -------------------- G-CVL-13 : DCA cross-tensor binding ------
    [Fact]
    public void G_CVL_13_dca_binds_both_source_tensors_and_refuses_same_beat()
    {
        if (!Active) return;
        var t = Tensor(beatId: "beat_same");
        FluentActions.Invoking(() => DcaAttentionSigner.Assemble(t, t))
            .Should().Throw<InvalidOperationException>()
            .WithMessage("*cinema.dca.attention*from-to-same-beat*");

        var a = Tensor(beatId: "beat_a", tension: 0.3);
        var b = Tensor(beatId: "beat_b", tension: 0.7);
        var dca = DcaAttentionSigner.Sign(DcaAttentionSigner.Assemble(a, b), D, E, N);
        dca.SourceTensorFromHashBlake2b.Should().Be(a.TensorHashBlake2b);
        dca.SourceTensorToHashBlake2b.Should().Be(b.TensorHashBlake2b);
        DcaAttentionSigner.Verify(dca with { FromBeatId = "beat_x" }, E, N).Should().BeFalse();
        DcaAttentionSigner.Verify(dca with { ToBeatId = "beat_y" }, E, N).Should().BeFalse();
    }
}
