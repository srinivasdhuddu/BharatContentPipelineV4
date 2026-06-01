// Bharat Cinema OS - Epic G4 tests. VfxIntelligenceDeriver
// cross-binding + plan/motif-reactivity suite. Retires D4
// (RVI placeholder hash) by proving the VFX receipt is a function
// of (signed request, signed tensor, signed plan, motif hash) and
// every binding failure surfaces with cinema.rvi.vfx namespace.

using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Rvi.V1;
using SharedLibrary.Intelligence.Upc.V1;
using Xunit;

namespace IntegrationTests.Rvi;

[Trait("Phase", "Real-Rvi-G4-Deriver")]
public sealed class VfxIntelligenceDeriverTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private const string FixedUtcIso = "2026-05-04T12:00:00Z";
    private const string Beat = "beat_g4";
    private const string MotifA = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string MotifB = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

    private static CinemaOsRequest SignedRequest(string jobId = "job_g4")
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

    private static UpcPerformancePlanReceipt SignedPlan(EnsEmotionalTensor tensor, string storyNodeId = "node_g4")
    {
        var draft = UpcPerformancePlanSigner.Assemble(
            storyNodeId: storyNodeId,
            nativityLane: "N13Sanskrit",
            embodimentId: "embodiment_krishna",
            tensor: tensor,
            rigCurvesHashBlake2b: new string('1', 64),
            cameraPathHashBlake2b: new string('2', 64),
            environmentHashBlake2b: new string('3', 64),
            bgmStemsHashBlake2b: new string('4', 64),
            vfxCuesHashBlake2b: new string('5', 64),
            lipsyncCurvesHashBlake2b: new string('6', 64));
        return UpcPerformancePlanSigner.Sign(draft, D, E, N);
    }

    private static RviVfxReceipt DeriveAndSign(
        string motifHash = MotifA, string storyNodeId = "node_g4",
        double tension = 0.5, double divinity = 0.5, double grief = 0.5, double intimacy = 0.5,
        double awe = 0.5, double fear = 0.5, double hope = 0.5, double warPressure = 0.5)
    {
        var request = SignedRequest();
        var tensor = SignedTensor(
            tension: tension, divinity: divinity, grief: grief, intimacy: intimacy,
            awe: awe, fear: fear, hope: hope, warPressure: warPressure);
        var plan = SignedPlan(tensor, storyNodeId);
        var unsigned = VfxIntelligenceDeriver.Derive(request, tensor, plan, motifHash);
        return RviVfxSigner.Sign(unsigned, D, E, N);
    }

    [Fact]
    public void Happy_path_produces_signed_verifying_receipt()
    {
        var r = DeriveAndSign();
        RviVfxSigner.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(RviVfxReceipt.SchemaTag);
        r.BeatId.Should().Be(Beat);
        r.StoryAxisTag.Should().Be("T7KrishnaArjunaMythology");
        r.NativityAxisTag.Should().Be("N13Sanskrit");
    }

    [Fact]
    public void Replay_is_byte_identical()
    {
        var a = DeriveAndSign();
        var b = DeriveAndSign();
        a.VfxHashBlake2b.Should().Be(b.VfxHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Plan_change_changes_signature()
    {
        var a = DeriveAndSign(storyNodeId: "node_g4_a");
        var b = DeriveAndSign(storyNodeId: "node_g4_b");
        a.VfxHashBlake2b.Should().NotBe(b.VfxHashBlake2b);
        a.SignatureHex.Should().NotBe(b.SignatureHex);
    }

    [Fact]
    public void Motif_change_changes_signature()
    {
        var a = DeriveAndSign(motifHash: MotifA);
        var b = DeriveAndSign(motifHash: MotifB);
        a.VfxHashBlake2b.Should().NotBe(b.VfxHashBlake2b);
        a.SignatureHex.Should().NotBe(b.SignatureHex);
    }

    [Fact]
    public void War_and_fear_still_drive_destruction()
    {
        var calm = DeriveAndSign(warPressure: 0.0, fear: 0.0);
        var blaze = DeriveAndSign(warPressure: 1.0, fear: 1.0);
        blaze.DestructionIntensity.Should().BeGreaterThan(calm.DestructionIntensity);
    }

    [Fact]
    public void Coupling_bounded()
    {
        var a = DeriveAndSign(storyNodeId: "node_g4_a", motifHash: MotifA);
        var b = DeriveAndSign(storyNodeId: "node_g4_b", motifHash: MotifB);
        System.Math.Abs(a.AuraIntensity - b.AuraIntensity).Should().BeLessThan(0.21);
        System.Math.Abs(a.DestructionIntensity - b.DestructionIntensity).Should().BeLessThan(0.21);
    }

    [Fact]
    public void Unsigned_request_throws_with_namespace()
    {
        var unsignedRequest = CinemaOsRequestSigner.Assemble(
            "job_g4", StoryCategory.T7KrishnaArjunaMythology, NativityLane.N13Sanskrit,
            OutputFormat.F6MythologicalRuntime, DimensionalStyle.Dim3DPlus25D, seed: 42, utcIso: FixedUtcIso);
        var tensor = SignedTensor();
        var plan = SignedPlan(tensor);
        var act = () => VfxIntelligenceDeriver.Derive(unsignedRequest, tensor, plan, MotifA);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.rvi.vfx|request-unsigned*");
    }

    [Fact]
    public void Plan_beat_mismatch_throws_with_namespace()
    {
        var request = SignedRequest();
        var tensorForPlan = SignedTensor(beatId: "beat_other");
        var plan = SignedPlan(tensorForPlan);
        var tensorActual = SignedTensor(beatId: Beat);
        var act = () => VfxIntelligenceDeriver.Derive(request, tensorActual, plan, MotifA);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.rvi.vfx|plan-beat-mismatch*");
    }

    [Fact]
    public void Plan_tensor_hash_mismatch_throws_with_namespace()
    {
        var request = SignedRequest();
        var tensorForPlan = SignedTensor(grief: 0.1);
        var plan = SignedPlan(tensorForPlan);
        var tensorActual = SignedTensor(grief: 0.9);
        var act = () => VfxIntelligenceDeriver.Derive(request, tensorActual, plan, MotifA);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.rvi.vfx|plan-tensor-hash-mismatch*");
    }

    [Fact]
    public void Empty_motif_throws_with_namespace()
    {
        var request = SignedRequest();
        var tensor = SignedTensor();
        var plan = SignedPlan(tensor);
        var act = () => VfxIntelligenceDeriver.Derive(request, tensor, plan, "");
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.rvi.vfx|motif-hash-empty*");
    }

    [Fact]
    public void Malformed_motif_throws_with_namespace()
    {
        var request = SignedRequest();
        var tensor = SignedTensor();
        var plan = SignedPlan(tensor);
        var act = () => VfxIntelligenceDeriver.Derive(request, tensor, plan, "not-64-hex");
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.rvi.vfx|motif-hash-not-64hex*");
    }
}
