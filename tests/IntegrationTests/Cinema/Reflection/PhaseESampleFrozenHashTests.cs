// Phase E - Cross-deriver sample regression + reason-trace pinning.

using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1.AdaptiveMusic;
using SharedLibrary.Intelligence.Cinema.V1.MotionAndCamera;
using SharedLibrary.Intelligence.Cinema.V1.Reflection;
using SharedLibrary.Intelligence.Sml.V1;
using Xunit;

namespace IntegrationTests.Cinema.Reflection;

public class PhaseESampleFrozenHashTests
{
    [Fact]
    public void Serene_vs_war_tensors_yield_different_critique_and_audience()
    {
        var request = PhaseEFixtures.SignedRequest();
        var serene = PhaseEFixtures.SignedTensor("beat_krishna",
            tension: 0.05, divinity: 0.95, grief: 0.05, intimacy: 0.85,
            awe: 0.6, fear: 0.05, hope: 0.9, warPressure: 0.05);
        var war = PhaseEFixtures.SignedTensor("beat_arjuna",
            tension: 0.95, divinity: 0.1, grief: 0.7, intimacy: 0.1,
            awe: 0.9, fear: 0.9, hope: 0.1, warPressure: 0.95);

        var planA = PhaseEFixtures.SignedPlan(serene);
        var planB = PhaseEFixtures.SignedPlan(war);

        var motionA = MotionGrammarDeriver.Sign(
            MotionGrammarDeriver.Derive(request, serene, planA, "shot_e1", "embodiment_krishna", ArchetypeKind.Hero),
            PhaseEFixtures.D, PhaseEFixtures.E, PhaseEFixtures.N);
        var motionB = MotionGrammarDeriver.Sign(
            MotionGrammarDeriver.Derive(request, war, planB, "shot_e1", "embodiment_arjuna", ArchetypeKind.Villain),
            PhaseEFixtures.D, PhaseEFixtures.E, PhaseEFixtures.N);
        var attA = CinematicAttentionDeriver.Sign(
            CinematicAttentionDeriver.Derive(request, serene, planA, "shot_e1"),
            PhaseEFixtures.D, PhaseEFixtures.E, PhaseEFixtures.N);
        var attB = CinematicAttentionDeriver.Sign(
            CinematicAttentionDeriver.Derive(request, war, planB, "shot_e1"),
            PhaseEFixtures.D, PhaseEFixtures.E, PhaseEFixtures.N);
        var motA = MotifEngineDeriver.Sign(
            MotifEngineDeriver.Derive(request, serene, "embodiment_krishna", "Hero", 7),
            PhaseEFixtures.D, PhaseEFixtures.E, PhaseEFixtures.N);
        var motB = MotifEngineDeriver.Sign(
            MotifEngineDeriver.Derive(request, war, "embodiment_arjuna", "Villain", 7),
            PhaseEFixtures.D, PhaseEFixtures.E, PhaseEFixtures.N);

        var cA = ReflectiveCritic.Sign(
            ReflectiveCritic.Analyse(request, serene, motionA, attA, motA, PhaseEFixtures.FrameBytes),
            PhaseEFixtures.D, PhaseEFixtures.E, PhaseEFixtures.N);
        var cB = ReflectiveCritic.Sign(
            ReflectiveCritic.Analyse(request, war, motionB, attB, motB, PhaseEFixtures.FrameBytes),
            PhaseEFixtures.D, PhaseEFixtures.E, PhaseEFixtures.N);
        var oA = AudienceSimulator.Sign(AudienceSimulator.Observe(request, serene, cA),
            PhaseEFixtures.D, PhaseEFixtures.E, PhaseEFixtures.N);
        var oB = AudienceSimulator.Sign(AudienceSimulator.Observe(request, war, cB),
            PhaseEFixtures.D, PhaseEFixtures.E, PhaseEFixtures.N);

        cA.CritiqueHashBlake2b.Should().NotBe(cB.CritiqueHashBlake2b);
        oA.ObservationHashBlake2b.Should().NotBe(oB.ObservationHashBlake2b);
        cA.Verdict.Should().BeTrue();
        cB.Verdict.Should().BeFalse();
    }

    [Fact]
    public void Reason_trace_namespaces_are_locked()
    {
        ReflectiveCritic.Ns.Should().Be("cinema.reflect.critic");
        AudienceSimulator.Ns.Should().Be("cinema.reflect.audience");
        RegenerationLoop.Ns.Should().Be("cinema.reflect.regen");
    }
}
