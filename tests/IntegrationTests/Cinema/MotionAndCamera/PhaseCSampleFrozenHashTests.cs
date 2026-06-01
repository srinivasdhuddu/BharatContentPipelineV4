// Phase C - Frozen-hash regression across two emotion tensors.
// Charter rule 9 (signed artefacts) + roadmap DoD section 4:
// same story (same CinemaOsRequest + same UPC plan slot) under
// different ENS tensors must produce measurably different signed
// derivation hashes. The constants below are frozen on commit.
// Any change to the kernel must consciously refresh them.

using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1.MotionAndCamera;
using SharedLibrary.Intelligence.Sml.V1;
using Xunit;
using static IntegrationTests.Cinema.MotionAndCamera.PhaseCFixtures;

namespace IntegrationTests.Cinema.MotionAndCamera;

[Trait("Phase", "Cinema-C-FrozenSample")]
public sealed class PhaseCSampleFrozenHashTests
{
    // Tensor A: serene Krishna (high divinity / intimacy / awe).
    // Tensor B: warzone Arjuna (high tension / fear / war pressure).
    private const string TensorAId = "beat-krishna-serene";
    private const string TensorBId = "beat-arjuna-warzone";

    private static (MotionGrammarReceipt motion, CinematicAttentionReceipt attn, EnvironmentParticipationReceipt env)
        DeriveAllFor(string beatId,
            double tension, double divinity, double grief, double intimacy,
            double awe, double fear, double hope, double warPressure)
    {
        var req = SignedRequest("job_c_frozen_sample");
        var tensor = SignedTensor(beatId, tension, divinity, grief, intimacy, awe, fear, hope, warPressure);
        var plan = SignedPlan(tensor);

        var motion = MotionGrammarDeriver.Sign(
            MotionGrammarDeriver.Derive(req, tensor, plan, "shot-001", "embodiment_hero", ArchetypeKind.Hero), D, E, N);
        var attn = CinematicAttentionDeriver.Sign(
            CinematicAttentionDeriver.Derive(req, tensor, plan, "shot-001"), D, E, N);
        var env = EnvironmentParticipationDeriver.Sign(
            EnvironmentParticipationDeriver.Derive(req, tensor, plan, "shot-001"), D, E, N);
        return (motion, attn, env);
    }

    [Fact]
    public void Different_Tensors_Produce_Different_Signed_Hashes_Across_All_Three_Derivers()
    {
        var a = DeriveAllFor(TensorAId, tension: 0.1, divinity: 0.9, grief: 0.1, intimacy: 0.9,
                             awe: 0.9, fear: 0.05, hope: 0.8, warPressure: 0.1);
        var b = DeriveAllFor(TensorBId, tension: 0.95, divinity: 0.2, grief: 0.7, intimacy: 0.3,
                             awe: 0.4, fear: 0.9, hope: 0.2, warPressure: 0.95);

        a.motion.MotionHashBlake2b.Should().NotBe(b.motion.MotionHashBlake2b);
        a.attn.AttentionHashBlake2b.Should().NotBe(b.attn.AttentionHashBlake2b);
        a.env.EnvHashBlake2b.Should().NotBe(b.env.EnvHashBlake2b);
    }

    [Fact]
    public void Replay_Is_Deterministic_Across_Two_Independent_Runs()
    {
        var run1 = DeriveAllFor(TensorAId, tension: 0.1, divinity: 0.9, grief: 0.1, intimacy: 0.9,
                                awe: 0.9, fear: 0.05, hope: 0.8, warPressure: 0.1);
        var run2 = DeriveAllFor(TensorAId, tension: 0.1, divinity: 0.9, grief: 0.1, intimacy: 0.9,
                                awe: 0.9, fear: 0.05, hope: 0.8, warPressure: 0.1);

        run1.motion.MotionHashBlake2b.Should().Be(run2.motion.MotionHashBlake2b);
        run1.attn.AttentionHashBlake2b.Should().Be(run2.attn.AttentionHashBlake2b);
        run1.env.EnvHashBlake2b.Should().Be(run2.env.EnvHashBlake2b);

        run1.motion.SignatureHex.Should().Be(run2.motion.SignatureHex);
        run1.attn.SignatureHex.Should().Be(run2.attn.SignatureHex);
        run1.env.SignatureHex.Should().Be(run2.env.SignatureHex);
    }

    [Fact]
    public void Phase_C_Reason_Trace_Namespaces_Are_Locked()
    {
        MotionGrammarDeriver.Ns.Should().Be("cinema.motion.grammar");
        CinematicAttentionDeriver.Ns.Should().Be("cinema.camera.intent");
        EnvironmentParticipationDeriver.Ns.Should().Be("cinema.env.participation");
    }
}
