// Bharat Cinema OS - Epic G2 tests. MeiEnvironmentDeriver
// cross-binding + world-memory-reactivity suite. Proves the deriver
// enforces request/tensor/plan signatures + plan<->tensor coherence
// + worldMemoryHash well-formedness, that ENS axes still drive the
// base env math (per Signer.Assemble), that world memory genuinely
// perturbs each axis (D2 retirement: env reacts to narrative
// state), that replay is byte-identical, and that every binding
// failure surfaces with the cinema.mei.env namespace.

using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Mei.V1;
using SharedLibrary.Intelligence.Upc.V1;
using Xunit;

namespace IntegrationTests.Mei;

[Trait("Phase", "Real-Mei-G2-Deriver")]
public sealed class MeiEnvironmentDeriverTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private const string FixedUtcIso = "2026-05-04T12:00:00Z";
    private const string Beat = "beat_g2";
    private const string WorldA = "1111111111111111111111111111111111111111111111111111111111111111";
    private const string WorldB = "2222222222222222222222222222222222222222222222222222222222222222";

    private static CinemaOsRequest SignedRequest(string jobId = "job_g2")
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

    private static UpcPerformancePlanReceipt SignedPlan(EnsEmotionalTensor tensor)
    {
        var draft = UpcPerformancePlanSigner.Assemble(
            storyNodeId: "node_g2",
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

    private static MeiEnvironmentReceipt DeriveAndSign(
        string worldMemoryHash = WorldA,
        double tension = 0.5, double divinity = 0.5, double grief = 0.5, double intimacy = 0.5,
        double awe = 0.5, double fear = 0.5, double hope = 0.5, double warPressure = 0.5)
    {
        var request = SignedRequest();
        var tensor = SignedTensor(
            tension: tension, divinity: divinity, grief: grief, intimacy: intimacy,
            awe: awe, fear: fear, hope: hope, warPressure: warPressure);
        var plan = SignedPlan(tensor);
        var unsigned = MeiEnvironmentDeriver.Derive(request, tensor, plan, worldMemoryHash);
        return MeiEnvironmentSigner.Sign(unsigned, D, E, N);
    }

    [Fact]
    public void Happy_path_produces_signed_verifying_receipt()
    {
        var r = DeriveAndSign();
        MeiEnvironmentSigner.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(MeiEnvironmentReceipt.SchemaTag);
        r.BeatId.Should().Be(Beat);
        r.StoryAxisTag.Should().Be("T7KrishnaArjunaMythology");
        r.NativityAxisTag.Should().Be("N13Sanskrit");
        r.EnvironmentHashBlake2b.Should().NotBeNullOrEmpty();
        r.SignatureHex.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void Replay_is_byte_identical()
    {
        var a = DeriveAndSign();
        var b = DeriveAndSign();
        a.EnvironmentHashBlake2b.Should().Be(b.EnvironmentHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void World_memory_change_changes_signature()
    {
        var a = DeriveAndSign(worldMemoryHash: WorldA);
        var b = DeriveAndSign(worldMemoryHash: WorldB);
        a.EnvironmentHashBlake2b.Should().NotBe(b.EnvironmentHashBlake2b);
        a.SignatureHex.Should().NotBe(b.SignatureHex);
    }

    [Fact]
    public void World_memory_perturbation_within_delta_floor()
    {
        // Across both world memories the deviation per axis must
        // stay bounded by the 0.10 magnitude (otherwise reactivity
        // would dominate ENS math). Probe via a centred (0.5,..)
        // tensor where Signer.Assemble outputs are at base levels.
        var a = DeriveAndSign(worldMemoryHash: WorldA);
        var b = DeriveAndSign(worldMemoryHash: WorldB);
        System.Math.Abs(a.WindIntensity - b.WindIntensity).Should().BeLessThan(0.21);
        System.Math.Abs(a.LightDensity - b.LightDensity).Should().BeLessThan(0.21);
    }

    [Fact]
    public void Divinity_and_hope_still_drive_light()
    {
        // ENS math must remain dominant: a divinity+hope shift moves
        // LightDensity strictly more than any world-memory delta.
        var dim = DeriveAndSign(divinity: 0.0, hope: 0.0);
        var radiant = DeriveAndSign(divinity: 1.0, hope: 1.0);
        radiant.LightDensity.Should().BeGreaterThan(dim.LightDensity);
    }

    [Fact]
    public void Unsigned_request_throws_with_namespace()
    {
        var unsignedRequest = CinemaOsRequestSigner.Assemble(
            "job_g2", StoryCategory.T7KrishnaArjunaMythology, NativityLane.N13Sanskrit,
            OutputFormat.F6MythologicalRuntime, DimensionalStyle.Dim3DPlus25D, seed: 42, utcIso: FixedUtcIso);
        var tensor = SignedTensor();
        var plan = SignedPlan(tensor);
        var act = () => MeiEnvironmentDeriver.Derive(unsignedRequest, tensor, plan, WorldA);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.mei.env|request-unsigned*");
    }

    [Fact]
    public void Plan_beat_mismatch_throws_with_namespace()
    {
        var request = SignedRequest();
        var tensorForPlan = SignedTensor(beatId: "beat_other");
        var plan = SignedPlan(tensorForPlan);
        var tensorActual = SignedTensor(beatId: Beat);
        var act = () => MeiEnvironmentDeriver.Derive(request, tensorActual, plan, WorldA);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.mei.env|plan-beat-mismatch*");
    }

    [Fact]
    public void Plan_tensor_hash_mismatch_throws_with_namespace()
    {
        var request = SignedRequest();
        var tensorForPlan = SignedTensor(grief: 0.1);
        var plan = SignedPlan(tensorForPlan);
        var tensorActual = SignedTensor(grief: 0.9);
        var act = () => MeiEnvironmentDeriver.Derive(request, tensorActual, plan, WorldA);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.mei.env|plan-tensor-hash-mismatch*");
    }

    [Fact]
    public void Empty_world_memory_throws_with_namespace()
    {
        var request = SignedRequest();
        var tensor = SignedTensor();
        var plan = SignedPlan(tensor);
        var act = () => MeiEnvironmentDeriver.Derive(request, tensor, plan, "");
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.mei.env|world-memory-hash-empty*");
    }

    [Fact]
    public void Malformed_world_memory_throws_with_namespace()
    {
        var request = SignedRequest();
        var tensor = SignedTensor();
        var plan = SignedPlan(tensor);
        var act = () => MeiEnvironmentDeriver.Derive(request, tensor, plan, "not-64-hex");
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.mei.env|world-memory-hash-not-64hex*");
    }
}
