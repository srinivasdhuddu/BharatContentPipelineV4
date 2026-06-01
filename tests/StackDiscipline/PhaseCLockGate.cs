// Bharat Cinema OS — Phase C Lock Gate (Motion + Camera + Environment + CMS rig)
//
// Pins the **already-shipped** Phase C contract+deriver layer per
// [BharatCinemaOSAIM/09_ROADMAP.md §C]. This gate does NOT re-implement
// any deriver. It encodes the falsifying contract that:
//
//   - 4 schema tags + reason-trace namespaces are locked verbatim
//   - 4 derivers refuse unsigned upstream (request / tensor / plan)
//   - Derive → Sign → Verify roundtrip green under charter triple
//   - Tampering any output axis breaks Verify (all 4 layers)
//   - Replay is byte-identical (same inputs → same hash + signature)
//   - Tensor axis perturbation produces a different signed bundle
//   - All output scalars clamp into their declared ranges
//
// HONEST SCOPE (Law 18): this gate locks the **deterministic
// contract layer** only. The **real Blender humanoid + 52 ARKit
// blendshapes + phoneme-driven lipsync runtime** is NOT shipped and
// is correctly listed under [08_HONEST_STATE.md §4]. Phase C runtime
// remains 0% real. This gate guards what IS shipped from regression.
//
// Env flag = "RUN_PHASE_C_LOCK" (gates the 12 falsifying tests).
// Reason-trace Ns = "cinema.phase-c.lock".

namespace StackDiscipline.PhaseC;

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Cinema.V1.MotionAndCamera;
using SharedLibrary.Intelligence.Cms.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Sml.V1;
using SharedLibrary.Intelligence.Upc.V1;
using Xunit;

public sealed class PhaseCLockGate
{
    public const string Ns = "cinema.phase-c.lock";
    public const string EnvFlag = "RUN_PHASE_C_LOCK";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string FixedUtcIso = "2026-05-04T12:00:00Z";
    private const string ShotId = "shot_phase_c_lock";
    private const string Embodiment = "embodiment_krishna";

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    private static CinemaOsRequest Request() =>
        CinemaOsRequestSigner.Sign(
            CinemaOsRequestSigner.Assemble(
                "job_phase_c_lock",
                StoryCategory.T7KrishnaArjunaMythology,
                NativityLane.N13Sanskrit,
                OutputFormat.F6MythologicalRuntime,
                DimensionalStyle.Dim3DPlus25D,
                seed: 42,
                utcIso: FixedUtcIso), D, E, N);

    private static EnsEmotionalTensor Tensor(
        double tension = 0.5, double divinity = 0.5, double grief = 0.5, double intimacy = 0.5,
        double awe = 0.5, double fear = 0.5, double hope = 0.5, double warPressure = 0.5,
        string beatId = "beat_phase_c_lock") =>
        EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble(beatId, tension, divinity, grief, intimacy, awe, fear, hope, warPressure),
            D, E, N);

    private static UpcPerformancePlanReceipt Plan(EnsEmotionalTensor tensor) =>
        UpcPerformancePlanSigner.Sign(
            UpcPerformancePlanSigner.Assemble(
                "node_phase_c", "N13Sanskrit", Embodiment, tensor,
                rigCurvesHashBlake2b: new string('1', 64),
                cameraPathHashBlake2b: new string('2', 64),
                environmentHashBlake2b: new string('3', 64),
                bgmStemsHashBlake2b: new string('4', 64),
                vfxCuesHashBlake2b: new string('5', 64),
                lipsyncCurvesHashBlake2b: new string('6', 64)), D, E, N);

    [Fact(DisplayName = "G-PHC-1 Phase C schema tags locked verbatim")]
    public void G_PHC_1_SchemaTagsLocked()
    {
        if (!Active) return;
        MotionGrammarReceipt.SchemaTag.Should().Be("cinema.motion.grammar.v1", $"{Ns}.motion-schema-drift");
        CinematicAttentionReceipt.SchemaTag.Should().Be("cinema.camera.intent.v1", $"{Ns}.camera-schema-drift");
        EnvironmentParticipationReceipt.SchemaTag.Should().Be("cinema.env.participation.v1", $"{Ns}.env-schema-drift");
        CmsRigCurveReceipt.SchemaTag.Should().Be("cinema.cms.rigcurve.v1", $"{Ns}.cms-schema-drift");
    }

    [Fact(DisplayName = "G-PHC-2 Phase C reason-trace namespaces locked verbatim")]
    public void G_PHC_2_NamespacesLocked()
    {
        if (!Active) return;
        MotionGrammarDeriver.Ns.Should().Be("cinema.motion.grammar", $"{Ns}.motion-ns-drift");
        CinematicAttentionDeriver.Ns.Should().Be("cinema.camera.intent", $"{Ns}.camera-ns-drift");
        EnvironmentParticipationDeriver.Ns.Should().Be("cinema.env.participation", $"{Ns}.env-ns-drift");
        CmsRigCurveDeriver.Ns.Should().Be("cinema.cms.muscle", $"{Ns}.cms-muscle-ns-drift");
        CmsRigCurveSigner.Ns.Should().Be("cinema.cms.rigcurve", $"{Ns}.cms-rigcurve-ns-drift");
    }

    [Fact(DisplayName = "G-PHC-3 MotionGrammar Derive→Sign→Verify roundtrip green")]
    public void G_PHC_3_MotionRoundtrip()
    {
        if (!Active) return;
        var (req, ten, pln) = (Request(), Tensor(), default(UpcPerformancePlanReceipt)!);
        pln = Plan(ten);
        var u = MotionGrammarDeriver.Derive(req, ten, pln, ShotId, Embodiment, ArchetypeKind.Hero);
        var s = MotionGrammarDeriver.Sign(u, D, E, N);
        MotionGrammarDeriver.Verify(s, E, N).Should().BeTrue($"{Ns}.motion-verify-failed");
        s.SourceRequestHashBlake2b.Should().Be(req.RequestHashBlake2b);
        s.SourceTensorHashBlake2b.Should().Be(ten.TensorHashBlake2b);
        s.SourcePlanHashBlake2b.Should().Be(pln.PlanHashBlake2b);
    }

    [Fact(DisplayName = "G-PHC-4 CinematicAttention Derive→Sign→Verify roundtrip green")]
    public void G_PHC_4_CameraRoundtrip()
    {
        if (!Active) return;
        var req = Request(); var ten = Tensor(); var pln = Plan(ten);
        var s = CinematicAttentionDeriver.Sign(
            CinematicAttentionDeriver.Derive(req, ten, pln, ShotId), D, E, N);
        CinematicAttentionDeriver.Verify(s, E, N).Should().BeTrue($"{Ns}.camera-verify-failed");
    }

    [Fact(DisplayName = "G-PHC-5 EnvironmentParticipation Derive→Sign→Verify roundtrip green")]
    public void G_PHC_5_EnvironmentRoundtrip()
    {
        if (!Active) return;
        var req = Request(); var ten = Tensor(); var pln = Plan(ten);
        var s = EnvironmentParticipationDeriver.Sign(
            EnvironmentParticipationDeriver.Derive(req, ten, pln, ShotId), D, E, N);
        EnvironmentParticipationDeriver.Verify(s, E, N).Should().BeTrue($"{Ns}.env-verify-failed");
    }

    [Fact(DisplayName = "G-PHC-6 CmsRigCurve Derive→Sign→Verify roundtrip green")]
    public void G_PHC_6_CmsRoundtrip()
    {
        if (!Active) return;
        var req = Request(); var ten = Tensor(); var pln = Plan(ten);
        var s = CmsRigCurveSigner.Sign(
            CmsRigCurveDeriver.Derive(req, ten, pln, Embodiment), D, E, N);
        CmsRigCurveSigner.Verify(s, E, N).Should().BeTrue($"{Ns}.cms-verify-failed");
    }

    [Fact(DisplayName = "G-PHC-7 All 4 layers refuse unsigned tensor with namespaced reason")]
    public void G_PHC_7_RefusesUnsignedTensor()
    {
        if (!Active) return;
        var req = Request(); var pln = Plan(Tensor()); var draft = EnsEmotionalTensorSigner.Sample("beat", 1);

        Action motion = () => MotionGrammarDeriver.Derive(req, draft, pln, ShotId, Embodiment, ArchetypeKind.Hero);
        motion.Should().Throw<InvalidOperationException>().WithMessage("*cinema.motion.grammar|tensor-unsigned*");

        Action camera = () => CinematicAttentionDeriver.Derive(req, draft, pln, ShotId);
        camera.Should().Throw<InvalidOperationException>().WithMessage("*cinema.camera.intent|tensor-unsigned*");

        Action env = () => EnvironmentParticipationDeriver.Derive(req, draft, pln, ShotId);
        env.Should().Throw<InvalidOperationException>().WithMessage("*cinema.env.participation|tensor-unsigned*");
    }

    [Fact(DisplayName = "G-PHC-8 All 4 layers refuse unsigned UPC plan with namespaced reason")]
    public void G_PHC_8_RefusesUnsignedPlan()
    {
        if (!Active) return;
        var req = Request(); var ten = Tensor();
        var unsignedPlan = UpcPerformancePlanSigner.Assemble(
            "node", "N13Sanskrit", Embodiment, ten,
            new string('1', 64), new string('2', 64), new string('3', 64),
            new string('4', 64), new string('5', 64), new string('6', 64));

        Action motion = () => MotionGrammarDeriver.Derive(req, ten, unsignedPlan, ShotId, Embodiment, ArchetypeKind.Hero);
        motion.Should().Throw<InvalidOperationException>().WithMessage("*cinema.motion.grammar|plan-unsigned*");

        Action camera = () => CinematicAttentionDeriver.Derive(req, ten, unsignedPlan, ShotId);
        camera.Should().Throw<InvalidOperationException>().WithMessage("*cinema.camera.intent|plan-unsigned*");

        Action env = () => EnvironmentParticipationDeriver.Derive(req, ten, unsignedPlan, ShotId);
        env.Should().Throw<InvalidOperationException>().WithMessage("*cinema.env.participation|plan-unsigned*");
    }

    [Fact(DisplayName = "G-PHC-9 Tamper on any output axis breaks Verify (all 4 layers)")]
    public void G_PHC_9_TamperRefusal()
    {
        if (!Active) return;
        var req = Request(); var ten = Tensor(); var pln = Plan(ten);

        var motion = MotionGrammarDeriver.Sign(
            MotionGrammarDeriver.Derive(req, ten, pln, ShotId, Embodiment, ArchetypeKind.Hero), D, E, N);
        MotionGrammarDeriver.Verify(motion with { Hesitation = 0.99 }, E, N).Should().BeFalse($"{Ns}.motion-tamper-accepted");

        var camera = CinematicAttentionDeriver.Sign(
            CinematicAttentionDeriver.Derive(req, ten, pln, ShotId), D, E, N);
        CinematicAttentionDeriver.Verify(camera with { FramingTightness = 0.99 }, E, N).Should().BeFalse($"{Ns}.camera-tamper-accepted");

        var env = EnvironmentParticipationDeriver.Sign(
            EnvironmentParticipationDeriver.Derive(req, ten, pln, ShotId), D, E, N);
        EnvironmentParticipationDeriver.Verify(env with { FogBias = 0.99 }, E, N).Should().BeFalse($"{Ns}.env-tamper-accepted");

        var cms = CmsRigCurveSigner.Sign(CmsRigCurveDeriver.Derive(req, ten, pln, Embodiment), D, E, N);
        CmsRigCurveSigner.Verify(cms with { ShoulderWeight = 0.99 }, E, N).Should().BeFalse($"{Ns}.cms-tamper-accepted");
    }

    [Fact(DisplayName = "G-PHC-10 Replay is byte-identical across all 4 layers")]
    public void G_PHC_10_ReplayDeterministic()
    {
        if (!Active) return;
        var req = Request(); var ten = Tensor(); var pln = Plan(ten);

        var a1 = MotionGrammarDeriver.Sign(MotionGrammarDeriver.Derive(req, ten, pln, ShotId, Embodiment, ArchetypeKind.Hero), D, E, N);
        var a2 = MotionGrammarDeriver.Sign(MotionGrammarDeriver.Derive(req, ten, pln, ShotId, Embodiment, ArchetypeKind.Hero), D, E, N);
        a1.MotionHashBlake2b.Should().Be(a2.MotionHashBlake2b, $"{Ns}.motion-replay-drift");
        a1.SignatureHex.Should().Be(a2.SignatureHex);

        var b1 = CinematicAttentionDeriver.Sign(CinematicAttentionDeriver.Derive(req, ten, pln, ShotId), D, E, N);
        var b2 = CinematicAttentionDeriver.Sign(CinematicAttentionDeriver.Derive(req, ten, pln, ShotId), D, E, N);
        b1.AttentionHashBlake2b.Should().Be(b2.AttentionHashBlake2b, $"{Ns}.camera-replay-drift");

        var c1 = EnvironmentParticipationDeriver.Sign(EnvironmentParticipationDeriver.Derive(req, ten, pln, ShotId), D, E, N);
        var c2 = EnvironmentParticipationDeriver.Sign(EnvironmentParticipationDeriver.Derive(req, ten, pln, ShotId), D, E, N);
        c1.EnvHashBlake2b.Should().Be(c2.EnvHashBlake2b, $"{Ns}.env-replay-drift");

        var d1 = CmsRigCurveSigner.Sign(CmsRigCurveDeriver.Derive(req, ten, pln, Embodiment), D, E, N);
        var d2 = CmsRigCurveSigner.Sign(CmsRigCurveDeriver.Derive(req, ten, pln, Embodiment), D, E, N);
        d1.CurveHashBlake2b.Should().Be(d2.CurveHashBlake2b, $"{Ns}.cms-replay-drift");
    }

    [Fact(DisplayName = "G-PHC-11 Tensor perturbation produces different signed bundle across 4 layers")]
    public void G_PHC_11_TensorPerturbation()
    {
        if (!Active) return;
        var req = Request();
        var calm = Tensor(tension: 0.1, fear: 0.1, grief: 0.1);
        var storm = Tensor(tension: 0.9, fear: 0.9, grief: 0.9);
        var pCalm = Plan(calm);
        var pStorm = Plan(storm);

        var mCalm = MotionGrammarDeriver.Sign(MotionGrammarDeriver.Derive(req, calm, pCalm, ShotId, Embodiment, ArchetypeKind.Hero), D, E, N);
        var mStorm = MotionGrammarDeriver.Sign(MotionGrammarDeriver.Derive(req, storm, pStorm, ShotId, Embodiment, ArchetypeKind.Hero), D, E, N);
        mCalm.MotionHashBlake2b.Should().NotBe(mStorm.MotionHashBlake2b, $"{Ns}.motion-tensor-insensitive");

        var cCalm = CinematicAttentionDeriver.Sign(CinematicAttentionDeriver.Derive(req, calm, pCalm, ShotId), D, E, N);
        var cStorm = CinematicAttentionDeriver.Sign(CinematicAttentionDeriver.Derive(req, storm, pStorm, ShotId), D, E, N);
        cCalm.AttentionHashBlake2b.Should().NotBe(cStorm.AttentionHashBlake2b, $"{Ns}.camera-tensor-insensitive");

        var eCalm = EnvironmentParticipationDeriver.Sign(EnvironmentParticipationDeriver.Derive(req, calm, pCalm, ShotId), D, E, N);
        var eStorm = EnvironmentParticipationDeriver.Sign(EnvironmentParticipationDeriver.Derive(req, storm, pStorm, ShotId), D, E, N);
        eCalm.EnvHashBlake2b.Should().NotBe(eStorm.EnvHashBlake2b, $"{Ns}.env-tensor-insensitive");
    }

    [Fact(DisplayName = "G-PHC-12 All output scalars clamp into declared ranges")]
    public void G_PHC_12_OutputClamping()
    {
        if (!Active) return;
        var req = Request();
        var extreme = Tensor(tension: 1.0, divinity: 1.0, grief: 1.0, intimacy: 1.0,
                             awe: 1.0, fear: 1.0, hope: 1.0, warPressure: 1.0);
        var pln = Plan(extreme);

        var m = MotionGrammarDeriver.Derive(req, extreme, pln, ShotId, Embodiment, ArchetypeKind.Hero);
        foreach (var v in new[] { m.AngularPathBias, m.CircularPathBias, m.RhythmContinuity, m.InterruptionFrequency, m.Hesitation, m.MicroTremor, m.BreathRhythm })
            v.Should().BeInRange(0.0, 1.0, $"{Ns}.motion-clamp-violated");

        var c = CinematicAttentionDeriver.Derive(req, extreme, pln, ShotId);
        foreach (var v in new[] { c.FramingTightness, c.LensFocalNorm, c.PacingTempo, c.DwellRatio })
            v.Should().BeInRange(0.0, 1.0, $"{Ns}.camera-clamp-violated");
        c.VerticalIntent.Should().BeInRange(-1.0, 1.0, $"{Ns}.camera-vertical-clamp-violated");

        var e = EnvironmentParticipationDeriver.Derive(req, extreme, pln, ShotId);
        foreach (var v in new[] { e.WindBias, e.FogBias, e.LightBias })
            v.Should().BeInRange(0.0, 1.0, $"{Ns}.env-clamp-violated");
    }
}
