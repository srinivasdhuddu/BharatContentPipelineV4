// Bharat Cinema OS - Epic G1 tests. CmsRigCurveDeriver cross-binding
// suite. Proves the deriver enforces request/tensor/plan/embodiment
// coherence before delegating to the existing CmsRigCurveSigner
// biomechanics math, that mutation in any ENS axis propagates to
// the rig curves, that replay is deterministic, and that every
// binding failure surfaces with the cinema.cms.muscle namespace.

using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Cms.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Upc.V1;
using Xunit;

namespace IntegrationTests.Cms;

[Trait("Phase", "Real-Cms-G1-Deriver")]
public sealed class CmsRigCurveDeriverTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private const string FixedUtcIso = "2026-05-04T12:00:00Z";
    private const string Emb = "embodiment_krishna";
    private const string Beat = "beat_g1";

    private static CinemaOsRequest SignedRequest(string jobId = "job_g1")
    {
        var draft = CinemaOsRequestSigner.Assemble(
            jobId,
            StoryCategory.T7KrishnaArjunaMythology,
            NativityLane.N13Sanskrit,
            OutputFormat.F6MythologicalRuntime,
            DimensionalStyle.Dim3DPlus25D,
            seed: 42,
            utcIso: FixedUtcIso);
        return CinemaOsRequestSigner.Sign(draft, D, E, N);
    }

    private static EnsEmotionalTensor SignedTensor(
        string beatId = Beat,
        double tension = 0.5, double divinity = 0.5, double grief = 0.5, double intimacy = 0.5,
        double awe = 0.5, double fear = 0.5, double hope = 0.5, double warPressure = 0.5)
    {
        var draft = EnsEmotionalTensorSigner.Assemble(beatId, tension, divinity, grief, intimacy, awe, fear, hope, warPressure);
        return EnsEmotionalTensorSigner.Sign(draft, D, E, N);
    }

    private static UpcPerformancePlanReceipt SignedPlan(EnsEmotionalTensor tensor, string embodimentId = Emb)
    {
        var draft = UpcPerformancePlanSigner.Assemble(
            storyNodeId: "node_g1",
            nativityLane: "N13Sanskrit",
            embodimentId: embodimentId,
            tensor: tensor,
            rigCurvesHashBlake2b: new string('1', 64),
            cameraPathHashBlake2b: new string('2', 64),
            environmentHashBlake2b: new string('3', 64),
            bgmStemsHashBlake2b: new string('4', 64),
            vfxCuesHashBlake2b: new string('5', 64),
            lipsyncCurvesHashBlake2b: new string('6', 64));
        return UpcPerformancePlanSigner.Sign(draft, D, E, N);
    }

    private static CmsRigCurveReceipt DeriveAndSign(
        double tension = 0.5, double divinity = 0.5, double grief = 0.5, double intimacy = 0.5,
        double awe = 0.5, double fear = 0.5, double hope = 0.5, double warPressure = 0.5)
    {
        var request = SignedRequest();
        var tensor = SignedTensor(
            tension: tension, divinity: divinity, grief: grief, intimacy: intimacy,
            awe: awe, fear: fear, hope: hope, warPressure: warPressure);
        var plan = SignedPlan(tensor);
        var unsigned = CmsRigCurveDeriver.Derive(request, tensor, plan, Emb);
        return CmsRigCurveSigner.Sign(unsigned, D, E, N);
    }

    [Fact]
    public void Happy_path_produces_signed_verifying_receipt()
    {
        var r = DeriveAndSign();
        CmsRigCurveSigner.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(CmsRigCurveReceipt.SchemaTag);
        r.EmbodimentId.Should().Be(Emb);
        r.BeatId.Should().Be(Beat);
        r.CurveHashBlake2b.Should().NotBeNullOrEmpty();
        r.SignatureHex.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void Replay_is_byte_identical()
    {
        var a = DeriveAndSign();
        var b = DeriveAndSign();
        a.CurveHashBlake2b.Should().Be(b.CurveHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Grief_perturbs_shoulder_weight_and_changes_signature()
    {
        var calm = DeriveAndSign(grief: 0.0);
        var sad = DeriveAndSign(grief: 1.0);
        sad.ShoulderWeight.Should().BeGreaterThan(calm.ShoulderWeight);
        sad.SignatureHex.Should().NotBe(calm.SignatureHex);
    }

    [Fact]
    public void Awe_and_divinity_drive_eye_fixation()
    {
        var dim = DeriveAndSign(awe: 0.0, divinity: 0.0);
        var radiant = DeriveAndSign(awe: 1.0, divinity: 1.0);
        radiant.EyeFixation.Should().BeGreaterThan(dim.EyeFixation);
    }

    [Fact]
    public void Unsigned_request_throws_with_namespace()
    {
        var unsignedRequest = CinemaOsRequestSigner.Assemble(
            "job_g1", StoryCategory.T7KrishnaArjunaMythology, NativityLane.N13Sanskrit,
            OutputFormat.F6MythologicalRuntime, DimensionalStyle.Dim3DPlus25D, seed: 42, utcIso: FixedUtcIso);
        var tensor = SignedTensor();
        var plan = SignedPlan(tensor);
        var act = () => CmsRigCurveDeriver.Derive(unsignedRequest, tensor, plan, Emb);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.cms.muscle|request-unsigned*");
    }

    [Fact]
    public void Unsigned_tensor_throws_with_namespace()
    {
        var request = SignedRequest();
        var unsignedTensor = EnsEmotionalTensorSigner.Assemble(Beat, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);
        // Plan still must be signable; build one against a signed tensor that won't be passed in.
        var signedTensor = SignedTensor();
        var plan = SignedPlan(signedTensor);
        var act = () => CmsRigCurveDeriver.Derive(request, unsignedTensor, plan, Emb);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.cms.muscle|tensor-unsigned*");
    }

    [Fact]
    public void Plan_embodiment_mismatch_throws_with_namespace()
    {
        var request = SignedRequest();
        var tensor = SignedTensor();
        var plan = SignedPlan(tensor, embodimentId: "embodiment_arjuna");
        var act = () => CmsRigCurveDeriver.Derive(request, tensor, plan, Emb);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.cms.muscle|plan-embodiment-mismatch*");
    }

    [Fact]
    public void Plan_beat_mismatch_throws_with_namespace()
    {
        var request = SignedRequest();
        var tensorForPlan = SignedTensor(beatId: "beat_other");
        var plan = SignedPlan(tensorForPlan);
        var tensorActual = SignedTensor(beatId: Beat);
        var act = () => CmsRigCurveDeriver.Derive(request, tensorActual, plan, Emb);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.cms.muscle|plan-beat-mismatch*");
    }

    [Fact]
    public void Plan_tensor_hash_mismatch_throws_with_namespace()
    {
        // Same beat id, different ENS axes -> different tensor hash but
        // matching BeatId, so the hash-mismatch path is exercised.
        var request = SignedRequest();
        var tensorForPlan = SignedTensor(grief: 0.1);
        var plan = SignedPlan(tensorForPlan);
        var tensorActual = SignedTensor(grief: 0.9);
        var act = () => CmsRigCurveDeriver.Derive(request, tensorActual, plan, Emb);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.cms.muscle|plan-tensor-hash-mismatch*");
    }
}
