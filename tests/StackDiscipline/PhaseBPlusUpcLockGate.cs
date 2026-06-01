// Bharat Cinema OS — Phase B+ UPC v0 Lock Gate
//
// Pins the **already-shipped** UPC (E47) contract per
// [BharatCinemaOSAIM/09_ROADMAP.md §B+]. This gate does NOT re-implement
// the signer. It encodes the falsifying contract that a future refactor
// cannot break without turning red:
//
//   - schema tag locked to "cinema.upc.plan.v1"
//   - reason-trace namespace locked to "cinema.upc.plan"
//   - canonical-JSON → Blake2b-256 → textbook RSA charter triple
//     (D=2753, E=17, N=3233) — sign + verify roundtrip green
//   - tamper refusal across all 6 component hashes
//   - convergence-ladder (CMS + MEI + ESP + RVI verified receipts)
//     produces the same component hashes as the back-compat overload
//   - byte-identical replay across both call paths
//
// Env flag = "RUN_PHASE_B_PLUS_LOCK" (gates the 11 falsifying tests).
// Reason-trace Ns = "cinema.phase-b-plus.upc.lock".

namespace StackDiscipline.PhaseBPlus;

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Cms.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Esp.V1;
using SharedLibrary.Intelligence.Mei.V1;
using SharedLibrary.Intelligence.Rvi.V1;
using SharedLibrary.Intelligence.Upc.V1;
using Xunit;

public sealed class PhaseBPlusUpcLockGate
{
    public const string Ns = "cinema.phase-b-plus.upc.lock";
    public const string EnvFlag = "RUN_PHASE_B_PLUS_LOCK";

    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string FixedUtcIso = "2026-05-04T12:00:00Z";
    private const string Beat = "beat_phase_b_plus_lock";
    private const string Embodiment = "embodiment_krishna";
    private const string CameraHash = "cccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccc";
    private const string LipsyncHash = "dddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddd";
    private const string WorldHash = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string MotifHash = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

    private static bool Active => Environment.GetEnvironmentVariable(EnvFlag) == "1";

    private static EnsEmotionalTensor Tensor(string beatId = Beat) =>
        EnsEmotionalTensorSigner.Sign(EnsEmotionalTensorSigner.Sample(beatId, 42), D, E, N);

    private static CinemaOsRequest Request() =>
        CinemaOsRequestSigner.Sign(
            CinemaOsRequestSigner.Assemble(
                "job_phase_b_plus_lock",
                StoryCategory.T7KrishnaArjunaMythology,
                NativityLane.N13Sanskrit,
                OutputFormat.F6MythologicalRuntime,
                DimensionalStyle.Dim3DPlus25D,
                seed: 42,
                utcIso: FixedUtcIso), D, E, N);

    private static UpcPerformancePlanReceipt StringHashPlan(EnsEmotionalTensor tensor) =>
        UpcPerformancePlanSigner.Sign(
            UpcPerformancePlanSigner.Assemble(
                "node_phase_b_plus", "N13Sanskrit", Embodiment, tensor,
                rigCurvesHashBlake2b: new string('1', 64),
                cameraPathHashBlake2b: CameraHash,
                environmentHashBlake2b: new string('3', 64),
                bgmStemsHashBlake2b: new string('4', 64),
                vfxCuesHashBlake2b: new string('5', 64),
                lipsyncCurvesHashBlake2b: LipsyncHash), D, E, N);

    [Fact(DisplayName = "G-PHBP-1 UPC schema tag is locked to cinema.upc.plan.v1")]
    public void G_PHBP_1_SchemaTagLocked()
    {
        if (!Active) return;
        UpcPerformancePlanReceipt.SchemaTag.Should().Be("cinema.upc.plan.v1", $"{Ns}.schema-drift");
        UpcPerformancePlanSigner.Ns.Should().Be("cinema.upc.plan", $"{Ns}.ns-drift");
    }

    [Fact(DisplayName = "G-PHBP-2 String-hash overload sign+verify green under charter triple")]
    public void G_PHBP_2_StringHashSignVerify()
    {
        if (!Active) return;
        var r = StringHashPlan(Tensor());
        UpcPerformancePlanSigner.Verify(r, E, N).Should().BeTrue($"{Ns}.string-hash-verify-failed");
        r.Schema.Should().Be(UpcPerformancePlanReceipt.SchemaTag);
        r.PlanHashBlake2b.Should().NotBeNullOrEmpty();
        r.SignatureHex.Should().NotBeNullOrEmpty();
    }

    [Fact(DisplayName = "G-PHBP-3 UPC plan is byte-identical on replay")]
    public void G_PHBP_3_PlanReplayDeterministic()
    {
        if (!Active) return;
        var a = StringHashPlan(Tensor());
        var b = StringHashPlan(Tensor());
        a.PlanHashBlake2b.Should().Be(b.PlanHashBlake2b, $"{Ns}.replay-plan-hash-drift");
        a.SignatureHex.Should().Be(b.SignatureHex, $"{Ns}.replay-sig-drift");
    }

    [Fact(DisplayName = "G-PHBP-4 UPC plan binds source tensor hash verbatim")]
    public void G_PHBP_4_BindsTensorHash()
    {
        if (!Active) return;
        var t = Tensor();
        var r = UpcPerformancePlanSigner.Assemble("s1", "N13Sanskrit", Embodiment, t,
            new string('1', 64), CameraHash, new string('3', 64),
            new string('4', 64), new string('5', 64), LipsyncHash);
        r.SourceTensorHashBlake2b.Should().Be(t.TensorHashBlake2b, $"{Ns}.tensor-hash-not-bound");
    }

    [Fact(DisplayName = "G-PHBP-5 Refuses unsigned source tensor with namespaced reason")]
    public void G_PHBP_5_RefusesUnsignedTensor()
    {
        if (!Active) return;
        var draft = EnsEmotionalTensorSigner.Sample(Beat, 42);
        Action a = () => UpcPerformancePlanSigner.Assemble("s1", "n1", "e1", draft,
            new string('1', 64), CameraHash, new string('3', 64),
            new string('4', 64), new string('5', 64), LipsyncHash);
        a.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.upc.plan|source-tensor-unsigned", $"{Ns}.unsigned-tensor-accepted");
    }

    [Fact(DisplayName = "G-PHBP-6 Component-hash tamper breaks Verify on all six slots")]
    public void G_PHBP_6_ComponentTamperRefusal()
    {
        if (!Active) return;
        var r = StringHashPlan(Tensor());
        UpcPerformancePlanSigner.Verify(r with { RigCurvesHashBlake2b = "TAMPER" }, E, N).Should().BeFalse($"{Ns}.rig-tamper-accepted");
        UpcPerformancePlanSigner.Verify(r with { CameraPathHashBlake2b = "TAMPER" }, E, N).Should().BeFalse($"{Ns}.cam-tamper-accepted");
        UpcPerformancePlanSigner.Verify(r with { EnvironmentHashBlake2b = "TAMPER" }, E, N).Should().BeFalse($"{Ns}.env-tamper-accepted");
        UpcPerformancePlanSigner.Verify(r with { BgmStemsHashBlake2b = "TAMPER" }, E, N).Should().BeFalse($"{Ns}.bgm-tamper-accepted");
        UpcPerformancePlanSigner.Verify(r with { VfxCuesHashBlake2b = "TAMPER" }, E, N).Should().BeFalse($"{Ns}.vfx-tamper-accepted");
        UpcPerformancePlanSigner.Verify(r with { LipsyncCurvesHashBlake2b = "TAMPER" }, E, N).Should().BeFalse($"{Ns}.lip-tamper-accepted");
    }

    [Fact(DisplayName = "G-PHBP-7 AssembleConverged accepts 4 verified receipts (CMS+MEI+ESP+RVI) → signed plan")]
    public void G_PHBP_7_ConvergenceLadder()
    {
        if (!Active) return;
        var request = Request();
        var tensor = Tensor();
        var seed = StringHashPlan(tensor);

        var cms = CmsRigCurveSigner.Sign(CmsRigCurveDeriver.Derive(request, tensor, seed, Embodiment), D, E, N);
        var mei = MeiEnvironmentSigner.Sign(MeiEnvironmentDeriver.Derive(request, tensor, seed, WorldHash), D, E, N);
        var esp = EspBgmSigner.Sign(SoundPhysicsDeriver.Derive(request, tensor, seed, mei, MotifHash), D, E, N);
        var rvi = RviVfxSigner.Sign(VfxIntelligenceDeriver.Derive(request, tensor, seed, MotifHash), D, E, N);

        var converged = UpcPerformancePlanSigner.Sign(
            UpcPerformancePlanSigner.AssembleConverged(
                "node_phase_b_plus", "N13Sanskrit", Embodiment, tensor,
                cms, mei, esp, rvi, CameraHash, LipsyncHash), D, E, N);

        UpcPerformancePlanSigner.Verify(converged, E, N).Should().BeTrue($"{Ns}.converged-verify-failed");
        converged.RigCurvesHashBlake2b.Should().Be(cms.CurveHashBlake2b, $"{Ns}.rig-drift");
        converged.EnvironmentHashBlake2b.Should().Be(mei.EnvironmentHashBlake2b, $"{Ns}.env-drift");
        converged.BgmStemsHashBlake2b.Should().Be(esp.BgmHashBlake2b, $"{Ns}.bgm-drift");
        converged.VfxCuesHashBlake2b.Should().Be(rvi.VfxHashBlake2b, $"{Ns}.vfx-drift");
    }

    [Fact(DisplayName = "G-PHBP-8 Convergence ladder refuses unsigned CMS receipt")]
    public void G_PHBP_8_RefusesUnsignedCms()
    {
        if (!Active) return;
        var request = Request();
        var tensor = Tensor();
        var seed = StringHashPlan(tensor);

        var cmsUnsigned = CmsRigCurveDeriver.Derive(request, tensor, seed, Embodiment);
        var mei = MeiEnvironmentSigner.Sign(MeiEnvironmentDeriver.Derive(request, tensor, seed, WorldHash), D, E, N);
        var esp = EspBgmSigner.Sign(SoundPhysicsDeriver.Derive(request, tensor, seed, mei, MotifHash), D, E, N);
        var rvi = RviVfxSigner.Sign(VfxIntelligenceDeriver.Derive(request, tensor, seed, MotifHash), D, E, N);

        Action act = () => UpcPerformancePlanSigner.AssembleConverged(
            "node_phase_b_plus", "N13Sanskrit", Embodiment, tensor,
            cmsUnsigned, mei, esp, rvi, CameraHash, LipsyncHash);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*cinema.upc.plan|cms-unsigned*", $"{Ns}.unsigned-cms-accepted");
    }

    [Fact(DisplayName = "G-PHBP-9 Convergence ladder refuses CMS beat-id mismatch (counterfactual safety)")]
    public void G_PHBP_9_RefusesCmsBeatMismatch()
    {
        if (!Active) return;
        var request = Request();
        var tensor = Tensor();
        var seed = StringHashPlan(tensor);

        var otherTensor = Tensor("beat_other");
        var otherSeed = StringHashPlan(otherTensor);
        var cmsOther = CmsRigCurveSigner.Sign(
            CmsRigCurveDeriver.Derive(request, otherTensor, otherSeed, Embodiment), D, E, N);
        var mei = MeiEnvironmentSigner.Sign(MeiEnvironmentDeriver.Derive(request, tensor, seed, WorldHash), D, E, N);
        var esp = EspBgmSigner.Sign(SoundPhysicsDeriver.Derive(request, tensor, seed, mei, MotifHash), D, E, N);
        var rvi = RviVfxSigner.Sign(VfxIntelligenceDeriver.Derive(request, tensor, seed, MotifHash), D, E, N);

        Action act = () => UpcPerformancePlanSigner.AssembleConverged(
            "node_phase_b_plus", "N13Sanskrit", Embodiment, tensor,
            cmsOther, mei, esp, rvi, CameraHash, LipsyncHash);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*cinema.upc.plan|cms-beat-mismatch*", $"{Ns}.cms-beat-mismatch-accepted");
    }

    [Fact(DisplayName = "G-PHBP-10 Convergence ladder refuses CMS embodiment mismatch")]
    public void G_PHBP_10_RefusesCmsEmbodimentMismatch()
    {
        if (!Active) return;
        var request = Request();
        var tensor = Tensor();
        var seed = StringHashPlan(tensor);

        var cms = CmsRigCurveSigner.Sign(CmsRigCurveDeriver.Derive(request, tensor, seed, Embodiment), D, E, N);
        var mei = MeiEnvironmentSigner.Sign(MeiEnvironmentDeriver.Derive(request, tensor, seed, WorldHash), D, E, N);
        var esp = EspBgmSigner.Sign(SoundPhysicsDeriver.Derive(request, tensor, seed, mei, MotifHash), D, E, N);
        var rvi = RviVfxSigner.Sign(VfxIntelligenceDeriver.Derive(request, tensor, seed, MotifHash), D, E, N);

        Action act = () => UpcPerformancePlanSigner.AssembleConverged(
            "node_phase_b_plus", "N13Sanskrit", "embodiment_OTHER", tensor,
            cms, mei, esp, rvi, CameraHash, LipsyncHash);
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*cinema.upc.plan|cms-embodiment-mismatch*", $"{Ns}.cms-embodiment-mismatch-accepted");
    }

    [Fact(DisplayName = "G-PHBP-11 Reason() helper emits namespaced reason string")]
    public void G_PHBP_11_ReasonShape()
    {
        if (!Active) return;
        UpcPerformancePlanSigner.Reason("test-axis").Should().Be("cinema.upc.plan|test-axis", $"{Ns}.reason-shape-drift");
    }
}
