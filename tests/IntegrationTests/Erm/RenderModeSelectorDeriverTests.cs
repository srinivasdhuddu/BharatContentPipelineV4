// Bharat Cinema OS - Epic G5a tests. RenderModeSelectorDeriver
// cross-binding + plan/world-reactivity suite. Retires D5
// (ERM single-mode) by proving the render bias receipt is a
// function of (signed request, signed tensor, signed plan, world
// memory hash) with every binding failure surfaced through the
// cinema.erm.render namespace.

using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Erm.V1;
using SharedLibrary.Intelligence.Upc.V1;
using Xunit;

namespace IntegrationTests.Erm;

[Trait("Phase", "Real-Erm-G5-Deriver")]
public sealed class RenderModeSelectorDeriverTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private const string FixedUtcIso = "2026-05-04T12:00:00Z";
    private const string Beat = "beat_g5a";
    private const string WorldA = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string WorldB = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

    private static CinemaOsRequest SignedRequest(string jobId = "job_g5a")
    {
        var draft = CinemaOsRequestSigner.Assemble(
            jobId, StoryCategory.T7KrishnaArjunaMythology, NativityLane.N13Sanskrit,
            OutputFormat.F6MythologicalRuntime, DimensionalStyle.Dim3DPlus25D, seed: 42, utcIso: FixedUtcIso);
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

    private static UpcPerformancePlanReceipt SignedPlan(EnsEmotionalTensor tensor, string storyNodeId = "node_g5a")
    {
        var draft = UpcPerformancePlanSigner.Assemble(
            storyNodeId, "N13Sanskrit", "embodiment_krishna",
            tensor,
            new string('1', 64), new string('2', 64), new string('3', 64),
            new string('4', 64), new string('5', 64), new string('6', 64));
        return UpcPerformancePlanSigner.Sign(draft, D, E, N);
    }

    private static ErmRenderReceipt DeriveAndSign(
        string worldHash = WorldA, string storyNodeId = "node_g5a",
        double divinity = 0.5, double awe = 0.5, double tension = 0.5, double fear = 0.5,
        double intimacy = 0.5, double hope = 0.5, double grief = 0.5, double warPressure = 0.5)
    {
        var request = SignedRequest();
        var tensor = SignedTensor(divinity: divinity, awe: awe, tension: tension, fear: fear,
            intimacy: intimacy, hope: hope, grief: grief, warPressure: warPressure);
        var plan = SignedPlan(tensor, storyNodeId);
        var unsigned = RenderModeSelectorDeriver.Derive(request, tensor, plan, worldHash);
        return ErmRenderSigner.Sign(unsigned, D, E, N);
    }

    [Fact]
    public void Happy_path_produces_signed_verifying_receipt()
    {
        var r = DeriveAndSign();
        ErmRenderSigner.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(ErmRenderReceipt.SchemaTag);
        r.BeatId.Should().Be(Beat);
        r.StoryAxisTag.Should().Be("T7KrishnaArjunaMythology");
        r.NativityAxisTag.Should().Be("N13Sanskrit");
    }

    [Fact]
    public void Replay_is_byte_identical()
    {
        var a = DeriveAndSign();
        var b = DeriveAndSign();
        a.RenderHashBlake2b.Should().Be(b.RenderHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void World_change_changes_signature()
    {
        var a = DeriveAndSign(worldHash: WorldA);
        var b = DeriveAndSign(worldHash: WorldB);
        a.SignatureHex.Should().NotBe(b.SignatureHex);
    }

    [Fact]
    public void Plan_change_changes_signature()
    {
        var a = DeriveAndSign(storyNodeId: "node_g5a_a");
        var b = DeriveAndSign(storyNodeId: "node_g5a_b");
        a.SignatureHex.Should().NotBe(b.SignatureHex);
    }

    [Fact]
    public void Divinity_and_awe_still_drive_diffusion()
    {
        var dark = DeriveAndSign(divinity: 0.0, awe: 0.0, tension: 1.0);
        var bright = DeriveAndSign(divinity: 1.0, awe: 1.0, tension: 0.0);
        bright.LightingDiffusion.Should().BeGreaterThan(dark.LightingDiffusion);
    }

    [Fact]
    public void Coupling_bounded()
    {
        var a = DeriveAndSign(storyNodeId: "node_g5a_a", worldHash: WorldA);
        var b = DeriveAndSign(storyNodeId: "node_g5a_b", worldHash: WorldB);
        System.Math.Abs(a.LightingDiffusion - b.LightingDiffusion).Should().BeLessThan(0.21);
        System.Math.Abs(a.DepthFalloff - b.DepthFalloff).Should().BeLessThan(0.21);
    }

    [Fact]
    public void Unsigned_request_throws_with_namespace()
    {
        var unsignedRequest = CinemaOsRequestSigner.Assemble(
            "job_g5a", StoryCategory.T7KrishnaArjunaMythology, NativityLane.N13Sanskrit,
            OutputFormat.F6MythologicalRuntime, DimensionalStyle.Dim3DPlus25D, seed: 42, utcIso: FixedUtcIso);
        var tensor = SignedTensor();
        var plan = SignedPlan(tensor);
        var act = () => RenderModeSelectorDeriver.Derive(unsignedRequest, tensor, plan, WorldA);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.erm.render|request-unsigned*");
    }

    [Fact]
    public void Plan_beat_mismatch_throws_with_namespace()
    {
        var request = SignedRequest();
        var tensorForPlan = SignedTensor(beatId: "beat_other");
        var plan = SignedPlan(tensorForPlan);
        var tensorActual = SignedTensor(beatId: Beat);
        var act = () => RenderModeSelectorDeriver.Derive(request, tensorActual, plan, WorldA);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.erm.render|plan-beat-mismatch*");
    }

    [Fact]
    public void Plan_tensor_hash_mismatch_throws_with_namespace()
    {
        var request = SignedRequest();
        var tensorForPlan = SignedTensor(grief: 0.1);
        var plan = SignedPlan(tensorForPlan);
        var tensorActual = SignedTensor(grief: 0.9);
        var act = () => RenderModeSelectorDeriver.Derive(request, tensorActual, plan, WorldA);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.erm.render|plan-tensor-hash-mismatch*");
    }

    [Fact]
    public void Empty_world_throws_with_namespace()
    {
        var request = SignedRequest();
        var tensor = SignedTensor();
        var plan = SignedPlan(tensor);
        var act = () => RenderModeSelectorDeriver.Derive(request, tensor, plan, "");
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.erm.render|world-memory-hash-empty*");
    }

    [Fact]
    public void Malformed_world_throws_with_namespace()
    {
        var request = SignedRequest();
        var tensor = SignedTensor();
        var plan = SignedPlan(tensor);
        var act = () => RenderModeSelectorDeriver.Derive(request, tensor, plan, "not-64-hex");
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.erm.render|world-memory-hash-not-64hex*");
    }
}
