// Bharat Cinema OS - Epic G6 tests. UpcPerformancePlanSigner
// .AssembleConverged: switches the 4 string-hash slots
// (rig, environment, bgm, vfx) to verified signed receipts
// (CMS, MEI, ESP, RVI). Camera + lipsync stay strings (not in
// convergence-ladder scope yet). Every receipt must be signed +
// beat-bound + source-tensor-bound to the parent tensor; CMS
// must additionally share embodimentId. Back-compat string
// overload preserved (covered by existing tests across the
// charter suite).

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

namespace IntegrationTests.Upc;

[Trait("Phase", "Real-Upc-G6-Converge")]
public sealed class UpcAssembleConvergedTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private const string FixedUtcIso = "2026-05-04T12:00:00Z";
    private const string Beat = "beat_g6";
    private const string Embodiment = "embodiment_krishna";
    private const string CameraHash = "cccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccccc";
    private const string LipsyncHash = "dddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddd";
    private const string WorldHash = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string MotifHash = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

    private static CinemaOsRequest SignedRequest()
    {
        var draft = CinemaOsRequestSigner.Assemble(
            "job_g6", StoryCategory.T7KrishnaArjunaMythology, NativityLane.N13Sanskrit,
            OutputFormat.F6MythologicalRuntime, DimensionalStyle.Dim3DPlus25D, seed: 42, utcIso: FixedUtcIso);
        return CinemaOsRequestSigner.Sign(draft, D, E, N);
    }

    private static EnsEmotionalTensor SignedTensor(string beatId = Beat, double divinity = 0.5, double grief = 0.5)
    {
        var draft = EnsEmotionalTensorSigner.Assemble(beatId, 0.5, divinity, grief, 0.5, 0.5, 0.5, 0.5, 0.5);
        return EnsEmotionalTensorSigner.Sign(draft, D, E, N);
    }

    private static UpcPerformancePlanReceipt SeedPlan(EnsEmotionalTensor tensor)
    {
        // Build a stand-in plan from string hashes so its
        // PlanHashBlake2b can drive the four downstream derivers.
        var draft = UpcPerformancePlanSigner.Assemble(
            "node_g6_seed", "N13Sanskrit", Embodiment, tensor,
            new string('1', 64), CameraHash, new string('3', 64),
            new string('4', 64), new string('5', 64), LipsyncHash);
        return UpcPerformancePlanSigner.Sign(draft, D, E, N);
    }

    private static (CmsRigCurveReceipt cms, MeiEnvironmentReceipt mei, EspBgmReceipt esp, RviVfxReceipt rvi)
        SignedReceipts(CinemaOsRequest request, EnsEmotionalTensor tensor, UpcPerformancePlanReceipt seedPlan)
    {
        var cmsU = global::SharedLibrary.Intelligence.Cms.V1.CmsRigCurveDeriver.Derive(request, tensor, seedPlan, Embodiment);
        var cms = CmsRigCurveSigner.Sign(cmsU, D, E, N);

        var meiU = global::SharedLibrary.Intelligence.Mei.V1.MeiEnvironmentDeriver.Derive(request, tensor, seedPlan, WorldHash);
        var mei = MeiEnvironmentSigner.Sign(meiU, D, E, N);

        var espU = global::SharedLibrary.Intelligence.Esp.V1.SoundPhysicsDeriver.Derive(request, tensor, seedPlan, mei, MotifHash);
        var esp = EspBgmSigner.Sign(espU, D, E, N);

        var rviU = global::SharedLibrary.Intelligence.Rvi.V1.VfxIntelligenceDeriver.Derive(request, tensor, seedPlan, MotifHash);
        var rvi = RviVfxSigner.Sign(rviU, D, E, N);

        return (cms, mei, esp, rvi);
    }

    [Fact]
    public void Happy_path_produces_signed_verifying_converged_plan()
    {
        var request = SignedRequest();
        var tensor = SignedTensor();
        var seed = SeedPlan(tensor);
        var (cms, mei, esp, rvi) = SignedReceipts(request, tensor, seed);

        var unsigned = UpcPerformancePlanSigner.AssembleConverged(
            "node_g6", "N13Sanskrit", Embodiment, tensor,
            cms, mei, esp, rvi, CameraHash, LipsyncHash);
        var converged = UpcPerformancePlanSigner.Sign(unsigned, D, E, N);

        UpcPerformancePlanSigner.Verify(converged, E, N).Should().BeTrue();
        converged.RigCurvesHashBlake2b.Should().Be(cms.CurveHashBlake2b);
        converged.EnvironmentHashBlake2b.Should().Be(mei.EnvironmentHashBlake2b);
        converged.BgmStemsHashBlake2b.Should().Be(esp.BgmHashBlake2b);
        converged.VfxCuesHashBlake2b.Should().Be(rvi.VfxHashBlake2b);
        converged.CameraPathHashBlake2b.Should().Be(CameraHash);
        converged.LipsyncCurvesHashBlake2b.Should().Be(LipsyncHash);
    }

    [Fact]
    public void Replay_is_byte_identical()
    {
        var request = SignedRequest();
        var tensor = SignedTensor();
        var seed = SeedPlan(tensor);
        var (cms, mei, esp, rvi) = SignedReceipts(request, tensor, seed);

        var a = UpcPerformancePlanSigner.Sign(
            UpcPerformancePlanSigner.AssembleConverged(
                "node_g6", "N13Sanskrit", Embodiment, tensor,
                cms, mei, esp, rvi, CameraHash, LipsyncHash), D, E, N);
        var b = UpcPerformancePlanSigner.Sign(
            UpcPerformancePlanSigner.AssembleConverged(
                "node_g6", "N13Sanskrit", Embodiment, tensor,
                cms, mei, esp, rvi, CameraHash, LipsyncHash), D, E, N);
        a.PlanHashBlake2b.Should().Be(b.PlanHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Tensor_change_changes_signature()
    {
        var request = SignedRequest();
        var t1 = SignedTensor(divinity: 0.3);
        var t2 = SignedTensor(divinity: 0.7);
        var seed1 = SeedPlan(t1);
        var seed2 = SeedPlan(t2);
        var (cms1, mei1, esp1, rvi1) = SignedReceipts(request, t1, seed1);
        var (cms2, mei2, esp2, rvi2) = SignedReceipts(request, t2, seed2);

        var a = UpcPerformancePlanSigner.Sign(
            UpcPerformancePlanSigner.AssembleConverged(
                "node_g6", "N13Sanskrit", Embodiment, t1, cms1, mei1, esp1, rvi1, CameraHash, LipsyncHash), D, E, N);
        var b = UpcPerformancePlanSigner.Sign(
            UpcPerformancePlanSigner.AssembleConverged(
                "node_g6", "N13Sanskrit", Embodiment, t2, cms2, mei2, esp2, rvi2, CameraHash, LipsyncHash), D, E, N);
        a.SignatureHex.Should().NotBe(b.SignatureHex);
    }

    [Fact]
    public void Unsigned_cms_throws_with_namespace()
    {
        var request = SignedRequest();
        var tensor = SignedTensor();
        var seed = SeedPlan(tensor);
        var (_, mei, esp, rvi) = SignedReceipts(request, tensor, seed);

        // Unsigned CMS = Derive without signing.
        var cmsUnsigned = global::SharedLibrary.Intelligence.Cms.V1.CmsRigCurveDeriver.Derive(request, tensor, seed, Embodiment);

        var act = () => UpcPerformancePlanSigner.AssembleConverged(
            "node_g6", "N13Sanskrit", Embodiment, tensor,
            cmsUnsigned, mei, esp, rvi, CameraHash, LipsyncHash);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.upc.plan|cms-unsigned*");
    }

    [Fact]
    public void Cms_beat_mismatch_throws_with_namespace()
    {
        var request = SignedRequest();
        var tensor = SignedTensor();
        var seed = SeedPlan(tensor);
        var (_, mei, esp, rvi) = SignedReceipts(request, tensor, seed);

        var tensorOther = SignedTensor(beatId: "beat_other");
        var seedOther = SeedPlan(tensorOther);
        var cmsOtherU = global::SharedLibrary.Intelligence.Cms.V1.CmsRigCurveDeriver.Derive(request, tensorOther, seedOther, Embodiment);
        var cmsOther = CmsRigCurveSigner.Sign(cmsOtherU, D, E, N);

        var act = () => UpcPerformancePlanSigner.AssembleConverged(
            "node_g6", "N13Sanskrit", Embodiment, tensor,
            cmsOther, mei, esp, rvi, CameraHash, LipsyncHash);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.upc.plan|cms-beat-mismatch*");
    }

    [Fact]
    public void Cms_embodiment_mismatch_throws_with_namespace()
    {
        var request = SignedRequest();
        var tensor = SignedTensor();
        var seed = SeedPlan(tensor);
        var (cms, mei, esp, rvi) = SignedReceipts(request, tensor, seed);

        var act = () => UpcPerformancePlanSigner.AssembleConverged(
            "node_g6", "N13Sanskrit", "embodiment_OTHER", tensor,
            cms, mei, esp, rvi, CameraHash, LipsyncHash);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.upc.plan|cms-embodiment-mismatch*");
    }

    [Fact]
    public void Mei_beat_mismatch_throws_with_namespace()
    {
        var request = SignedRequest();
        var tensor = SignedTensor();
        var seed = SeedPlan(tensor);
        var (cms, _, esp, rvi) = SignedReceipts(request, tensor, seed);

        var tensorOther = SignedTensor(beatId: "beat_other");
        var seedOther = SeedPlan(tensorOther);
        var meiOtherU = global::SharedLibrary.Intelligence.Mei.V1.MeiEnvironmentDeriver.Derive(request, tensorOther, seedOther, WorldHash);
        var meiOther = MeiEnvironmentSigner.Sign(meiOtherU, D, E, N);

        var act = () => UpcPerformancePlanSigner.AssembleConverged(
            "node_g6", "N13Sanskrit", Embodiment, tensor,
            cms, meiOther, esp, rvi, CameraHash, LipsyncHash);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.upc.plan|mei-beat-mismatch*");
    }

    [Fact]
    public void Esp_tensor_hash_mismatch_throws_with_namespace()
    {
        var request = SignedRequest();
        var tensor = SignedTensor(grief: 0.1);
        var seed = SeedPlan(tensor);
        var (cms, mei, _, rvi) = SignedReceipts(request, tensor, seed);

        var tensorOther = SignedTensor(grief: 0.9);
        var seedOther = SeedPlan(tensorOther);
        var (_, meiOther, _, _) = SignedReceipts(request, tensorOther, seedOther);
        var espOtherU = global::SharedLibrary.Intelligence.Esp.V1.SoundPhysicsDeriver.Derive(request, tensorOther, seedOther, meiOther, MotifHash);
        var espOther = EspBgmSigner.Sign(espOtherU, D, E, N);

        var act = () => UpcPerformancePlanSigner.AssembleConverged(
            "node_g6", "N13Sanskrit", Embodiment, tensor,
            cms, mei, espOther, rvi, CameraHash, LipsyncHash);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.upc.plan|esp-tensor-hash-mismatch*");
    }

    [Fact]
    public void Rvi_beat_mismatch_throws_with_namespace()
    {
        var request = SignedRequest();
        var tensor = SignedTensor();
        var seed = SeedPlan(tensor);
        var (cms, mei, esp, _) = SignedReceipts(request, tensor, seed);

        var tensorOther = SignedTensor(beatId: "beat_other");
        var seedOther = SeedPlan(tensorOther);
        var rviOtherU = global::SharedLibrary.Intelligence.Rvi.V1.VfxIntelligenceDeriver.Derive(request, tensorOther, seedOther, MotifHash);
        var rviOther = RviVfxSigner.Sign(rviOtherU, D, E, N);

        var act = () => UpcPerformancePlanSigner.AssembleConverged(
            "node_g6", "N13Sanskrit", Embodiment, tensor,
            cms, mei, esp, rviOther, CameraHash, LipsyncHash);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.upc.plan|rvi-beat-mismatch*");
    }

    [Fact]
    public void Unsigned_tensor_throws_with_namespace()
    {
        var request = SignedRequest();
        var unsignedTensor = EnsEmotionalTensorSigner.Assemble(Beat, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);
        var tensor = SignedTensor();
        var seed = SeedPlan(tensor);
        var (cms, mei, esp, rvi) = SignedReceipts(request, tensor, seed);

        var act = () => UpcPerformancePlanSigner.AssembleConverged(
            "node_g6", "N13Sanskrit", Embodiment, unsignedTensor,
            cms, mei, esp, rvi, CameraHash, LipsyncHash);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.upc.plan|source-tensor-unsigned*");
    }
}

