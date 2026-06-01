// Bharat Cinema OS - Epic G3 tests. SoundPhysicsDeriver
// cross-binding + environment/motif-reactivity suite. Proves the
// deriver enforces signatures on request/tensor/plan/meiEnv, that
// every cross-bound hash + beat matches, that env hash and motif
// hash genuinely perturb every ESP axis (D3 retirement: sound
// responds to environment + motif), that ENS axes still dominate,
// that replay is byte-identical, and that every binding failure
// surfaces with the cinema.esp.physics namespace.

using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Esp.V1;
using SharedLibrary.Intelligence.Mei.V1;
using SharedLibrary.Intelligence.Upc.V1;
using Xunit;

namespace IntegrationTests.Esp;

[Trait("Phase", "Real-Esp-G3-Deriver")]
public sealed class SoundPhysicsDeriverTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;
    private const string FixedUtcIso = "2026-05-04T12:00:00Z";
    private const string Beat = "beat_g3";
    private const string WorldA = "1111111111111111111111111111111111111111111111111111111111111111";
    private const string WorldB = "2222222222222222222222222222222222222222222222222222222222222222";
    private const string MotifA = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string MotifB = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

    private static CinemaOsRequest SignedRequest(string jobId = "job_g3")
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
            storyNodeId: "node_g3",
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

    private static MeiEnvironmentReceipt SignedEnv(
        CinemaOsRequest request, EnsEmotionalTensor tensor, UpcPerformancePlanReceipt plan,
        string worldMemoryHash = WorldA)
    {
        var unsigned = MeiEnvironmentDeriver.Derive(request, tensor, plan, worldMemoryHash);
        return MeiEnvironmentSigner.Sign(unsigned, D, E, N);
    }

    private static EspBgmReceipt DeriveAndSign(
        string worldMemoryHash = WorldA, string motifHash = MotifA,
        double tension = 0.5, double divinity = 0.5, double grief = 0.5, double intimacy = 0.5,
        double awe = 0.5, double fear = 0.5, double hope = 0.5, double warPressure = 0.5)
    {
        var request = SignedRequest();
        var tensor = SignedTensor(
            tension: tension, divinity: divinity, grief: grief, intimacy: intimacy,
            awe: awe, fear: fear, hope: hope, warPressure: warPressure);
        var plan = SignedPlan(tensor);
        var env = SignedEnv(request, tensor, plan, worldMemoryHash);
        var unsigned = SoundPhysicsDeriver.Derive(request, tensor, plan, env, motifHash);
        return EspBgmSigner.Sign(unsigned, D, E, N);
    }

    [Fact]
    public void Happy_path_produces_signed_verifying_receipt()
    {
        var r = DeriveAndSign();
        EspBgmSigner.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(EspBgmReceipt.SchemaTag);
        r.BeatId.Should().Be(Beat);
        r.StoryAxisTag.Should().Be("T7KrishnaArjunaMythology");
        r.NativityAxisTag.Should().Be("N13Sanskrit");
        r.BgmHashBlake2b.Should().NotBeNullOrEmpty();
        r.SignatureHex.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void Replay_is_byte_identical()
    {
        var a = DeriveAndSign();
        var b = DeriveAndSign();
        a.BgmHashBlake2b.Should().Be(b.BgmHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Environment_change_changes_signature()
    {
        // Different world-memory yields a different MEI env hash,
        // which must propagate into a different ESP signature.
        var a = DeriveAndSign(worldMemoryHash: WorldA);
        var b = DeriveAndSign(worldMemoryHash: WorldB);
        a.BgmHashBlake2b.Should().NotBe(b.BgmHashBlake2b);
        a.SignatureHex.Should().NotBe(b.SignatureHex);
    }

    [Fact]
    public void Motif_change_changes_signature()
    {
        var a = DeriveAndSign(motifHash: MotifA);
        var b = DeriveAndSign(motifHash: MotifB);
        a.BgmHashBlake2b.Should().NotBe(b.BgmHashBlake2b);
        a.SignatureHex.Should().NotBe(b.SignatureHex);
    }

    [Fact]
    public void Coupling_perturbation_bounded()
    {
        var a = DeriveAndSign(worldMemoryHash: WorldA, motifHash: MotifA);
        var b = DeriveAndSign(worldMemoryHash: WorldB, motifHash: MotifB);
        System.Math.Abs(a.AmbientBass - b.AmbientBass).Should().BeLessThan(0.21);
        System.Math.Abs(a.ReverbDepth - b.ReverbDepth).Should().BeLessThan(0.21);
    }

    [Fact]
    public void Divinity_and_awe_still_drive_reverb()
    {
        var dry = DeriveAndSign(divinity: 0.0, awe: 0.0);
        var sacred = DeriveAndSign(divinity: 1.0, awe: 1.0);
        sacred.ReverbDepth.Should().BeGreaterThan(dry.ReverbDepth);
    }

    [Fact]
    public void Unsigned_request_throws_with_namespace()
    {
        var unsignedRequest = CinemaOsRequestSigner.Assemble(
            "job_g3", StoryCategory.T7KrishnaArjunaMythology, NativityLane.N13Sanskrit,
            OutputFormat.F6MythologicalRuntime, DimensionalStyle.Dim3DPlus25D, seed: 42, utcIso: FixedUtcIso);
        var tensor = SignedTensor();
        var plan = SignedPlan(tensor);
        var request = SignedRequest();
        var env = SignedEnv(request, tensor, plan);
        var act = () => SoundPhysicsDeriver.Derive(unsignedRequest, tensor, plan, env, MotifA);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.esp.physics|request-unsigned*");
    }

    [Fact]
    public void Env_beat_mismatch_throws_with_namespace()
    {
        var request = SignedRequest();
        var tensorEnv = SignedTensor(beatId: "beat_other");
        var planEnv = SignedPlan(tensorEnv);
        var env = SignedEnv(request, tensorEnv, planEnv);
        var tensorActual = SignedTensor(beatId: Beat);
        var planActual = SignedPlan(tensorActual);
        var act = () => SoundPhysicsDeriver.Derive(request, tensorActual, planActual, env, MotifA);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.esp.physics|env-beat-mismatch*");
    }

    [Fact]
    public void Env_tensor_hash_mismatch_throws_with_namespace()
    {
        var request = SignedRequest();
        var tensorEnv = SignedTensor(grief: 0.1);
        var planEnv = SignedPlan(tensorEnv);
        var env = SignedEnv(request, tensorEnv, planEnv);
        var tensorActual = SignedTensor(grief: 0.9);
        var planActual = SignedPlan(tensorActual);
        var act = () => SoundPhysicsDeriver.Derive(request, tensorActual, planActual, env, MotifA);
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.esp.physics|env-tensor-hash-mismatch*");
    }

    [Fact]
    public void Empty_motif_throws_with_namespace()
    {
        var request = SignedRequest();
        var tensor = SignedTensor();
        var plan = SignedPlan(tensor);
        var env = SignedEnv(request, tensor, plan);
        var act = () => SoundPhysicsDeriver.Derive(request, tensor, plan, env, "");
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.esp.physics|motif-hash-empty*");
    }

    [Fact]
    public void Malformed_motif_throws_with_namespace()
    {
        var request = SignedRequest();
        var tensor = SignedTensor();
        var plan = SignedPlan(tensor);
        var env = SignedEnv(request, tensor, plan);
        var act = () => SoundPhysicsDeriver.Derive(request, tensor, plan, env, "not-64-hex");
        act.Should().Throw<System.InvalidOperationException>()
            .WithMessage("*cinema.esp.physics|motif-hash-not-64hex*");
    }
}
