// Phase E - ReflectiveCritic tests. Gate test #1: tampered frame
// breaks verify. Replay determinism. Score axes auditable.

using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1.AdaptiveMusic;
using SharedLibrary.Intelligence.Cinema.V1.MotionAndCamera;
using SharedLibrary.Intelligence.Cinema.V1.Reflection;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Sml.V1;
using Xunit;

namespace IntegrationTests.Cinema.Reflection;

public class ReflectiveCriticTests
{
    private static (MotionGrammarReceipt motion, CinematicAttentionReceipt att, MotifEngineReceipt motif) Stages(EnsEmotionalTensor tensor)
    {
        var request = PhaseEFixtures.SignedRequest();
        var plan = PhaseEFixtures.SignedPlan(tensor);
        var motion = MotionGrammarDeriver.Sign(
            MotionGrammarDeriver.Derive(request, tensor, plan, "shot_e1", "embodiment_krishna", ArchetypeKind.Hero),
            PhaseEFixtures.D, PhaseEFixtures.E, PhaseEFixtures.N);
        var att = CinematicAttentionDeriver.Sign(
            CinematicAttentionDeriver.Derive(request, tensor, plan, "shot_e1"),
            PhaseEFixtures.D, PhaseEFixtures.E, PhaseEFixtures.N);
        var motif = MotifEngineDeriver.Sign(
            MotifEngineDeriver.Derive(request, tensor, "embodiment_krishna", "Hero", 7),
            PhaseEFixtures.D, PhaseEFixtures.E, PhaseEFixtures.N);
        return (motion, att, motif);
    }

    [Fact]
    public void Sign_then_Verify_roundtrip_succeeds()
    {
        var request = PhaseEFixtures.SignedRequest();
        var tensor = PhaseEFixtures.SignedTensor();
        var (m, a, mo) = Stages(tensor);

        var draft = ReflectiveCritic.Analyse(request, tensor, m, a, mo, PhaseEFixtures.FrameBytes);
        var signed = ReflectiveCritic.Sign(draft, PhaseEFixtures.D, PhaseEFixtures.E, PhaseEFixtures.N);

        ReflectiveCritic.Verify(signed, PhaseEFixtures.E, PhaseEFixtures.N).Should().BeTrue();
        signed.SourceMotionHashBlake2b.Should().Be(m.MotionHashBlake2b);
        signed.SourceAttentionHashBlake2b.Should().Be(a.AttentionHashBlake2b);
        signed.SourceMotifHashBlake2b.Should().Be(mo.MotifHashBlake2b);
        signed.FrameDigestHashBlake2b.Should().NotBeNullOrEmpty();
        signed.EmotionalContinuity.Should().BeInRange(0, 1);
        signed.PacingFatigue.Should().BeInRange(0, 1);
        signed.SymbolicCoherence.Should().BeInRange(0, 1);
        signed.AttentionDrift.Should().BeInRange(0, 1);
    }

    [Fact]
    public void Tampered_frame_changes_frame_digest_and_breaks_signature_swap()
    {
        // Charter gate test: tampered frame triggers critique fail.
        var request = PhaseEFixtures.SignedRequest();
        var tensor = PhaseEFixtures.SignedTensor();
        var (m, a, mo) = Stages(tensor);

        var orig = ReflectiveCritic.Sign(
            ReflectiveCritic.Analyse(request, tensor, m, a, mo, PhaseEFixtures.FrameBytes),
            PhaseEFixtures.D, PhaseEFixtures.E, PhaseEFixtures.N);
        var tampered = ReflectiveCritic.Sign(
            ReflectiveCritic.Analyse(request, tensor, m, a, mo, PhaseEFixtures.TamperedFrameBytes),
            PhaseEFixtures.D, PhaseEFixtures.E, PhaseEFixtures.N);

        orig.FrameDigestHashBlake2b.Should().NotBe(tampered.FrameDigestHashBlake2b);
        orig.CritiqueHashBlake2b.Should().NotBe(tampered.CritiqueHashBlake2b);

        // Swapping in the tampered frame digest under the original
        // signature breaks verify.
        var spliced = orig with { FrameDigestHashBlake2b = tampered.FrameDigestHashBlake2b };
        ReflectiveCritic.Verify(spliced, PhaseEFixtures.E, PhaseEFixtures.N).Should().BeFalse();
    }

    [Fact]
    public void Replay_with_same_inputs_yields_identical_critique_hash()
    {
        var request = PhaseEFixtures.SignedRequest();
        var tensor = PhaseEFixtures.SignedTensor();
        var (m, a, mo) = Stages(tensor);

        var c1 = ReflectiveCritic.Sign(
            ReflectiveCritic.Analyse(request, tensor, m, a, mo, PhaseEFixtures.FrameBytes),
            PhaseEFixtures.D, PhaseEFixtures.E, PhaseEFixtures.N);
        var c2 = ReflectiveCritic.Sign(
            ReflectiveCritic.Analyse(request, tensor, m, a, mo, PhaseEFixtures.FrameBytes),
            PhaseEFixtures.D, PhaseEFixtures.E, PhaseEFixtures.N);

        c1.CritiqueHashBlake2b.Should().Be(c2.CritiqueHashBlake2b);
        c1.SignatureHex.Should().Be(c2.SignatureHex);
    }

    [Fact]
    public void Divinity_dominant_tensor_yields_high_symbolic_coherence()
    {
        var request = PhaseEFixtures.SignedRequest();
        var tensor = PhaseEFixtures.SignedTensor(divinity: 0.95, grief: 0.05, fear: 0.05, warPressure: 0.05);
        var (m, a, mo) = Stages(tensor);
        var c = ReflectiveCritic.Analyse(request, tensor, m, a, mo, PhaseEFixtures.FrameBytes);

        mo.ScaleName.Should().Be("ionian");
        c.SymbolicCoherence.Should().BeApproximately(0.95, 1e-6);
    }

    [Fact]
    public void Refuses_unsigned_motion()
    {
        var request = PhaseEFixtures.SignedRequest();
        var tensor = PhaseEFixtures.SignedTensor();
        var plan = PhaseEFixtures.SignedPlan(tensor);
        // Unsigned motion - skip the Sign step.
        var motion = MotionGrammarDeriver.Derive(request, tensor, plan, "shot_e1", "embodiment_krishna", ArchetypeKind.Hero);
        var (_, a, mo) = Stages(tensor);

        var act = () => ReflectiveCritic.Analyse(request, tensor, motion, a, mo, PhaseEFixtures.FrameBytes);
        act.Should().Throw<System.InvalidOperationException>().WithMessage("cinema.reflect.critic*motion-unsigned*");
    }

    [Fact]
    public void Empty_frame_bytes_refused()
    {
        var request = PhaseEFixtures.SignedRequest();
        var tensor = PhaseEFixtures.SignedTensor();
        var (m, a, mo) = Stages(tensor);
        var act = () => ReflectiveCritic.Analyse(request, tensor, m, a, mo, System.ReadOnlySpan<byte>.Empty);
        act.Should().Throw<System.InvalidOperationException>().WithMessage("cinema.reflect.critic*frames-empty*");
    }

    [Fact]
    public void Reason_trace_namespace_is_locked()
    {
        ReflectiveCritic.Ns.Should().Be("cinema.reflect.critic");
        ReflectiveCritic.Reason("xyz").Should().Be("cinema.reflect.critic|xyz");
    }
}
