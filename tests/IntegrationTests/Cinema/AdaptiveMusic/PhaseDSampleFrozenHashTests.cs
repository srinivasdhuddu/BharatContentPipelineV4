// Phase D - Cross-deriver sample regression + reason-trace pinning.

using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1.AdaptiveMusic;
using Xunit;

namespace IntegrationTests.Cinema.AdaptiveMusic;

public class PhaseDSampleFrozenHashTests
{
    [Fact]
    public void Serene_krishna_vs_warzone_arjuna_differ_across_all_derivers()
    {
        var request = PhaseDFixtures.SignedRequest();
        var serene = PhaseDFixtures.SignedTensor("beat_krishna", tension: 0.05, divinity: 0.95,
            grief: 0.05, intimacy: 0.85, awe: 0.8, fear: 0.0, hope: 0.9, warPressure: 0.0);
        var war = PhaseDFixtures.SignedTensor("beat_arjuna", tension: 0.95, divinity: 0.1,
            grief: 0.7, intimacy: 0.1, awe: 0.2, fear: 0.9, hope: 0.1, warPressure: 0.95);
        var planSerene = PhaseDFixtures.SignedPlan(serene);
        var planWar    = PhaseDFixtures.SignedPlan(war);

        var motifA = MotifEngineDeriver.Sign(
            MotifEngineDeriver.Derive(request, serene, "embodiment_krishna", "Hero", 11),
            PhaseDFixtures.D, PhaseDFixtures.E, PhaseDFixtures.N);
        var motifB = MotifEngineDeriver.Sign(
            MotifEngineDeriver.Derive(request, war, "embodiment_arjuna", "Hero", 11),
            PhaseDFixtures.D, PhaseDFixtures.E, PhaseDFixtures.N);
        var harmA = HarmonicEngineDeriver.Sign(
            HarmonicEngineDeriver.Derive(request, serene, planSerene, motifA),
            PhaseDFixtures.D, PhaseDFixtures.E, PhaseDFixtures.N);
        var harmB = HarmonicEngineDeriver.Sign(
            HarmonicEngineDeriver.Derive(request, war, planWar, motifB),
            PhaseDFixtures.D, PhaseDFixtures.E, PhaseDFixtures.N);
        var orchA = OrchestrationEngineDeriver.Sign(
            OrchestrationEngineDeriver.Derive(request, serene, motifA, harmA),
            PhaseDFixtures.D, PhaseDFixtures.E, PhaseDFixtures.N);
        var orchB = OrchestrationEngineDeriver.Sign(
            OrchestrationEngineDeriver.Derive(request, war, motifB, harmB),
            PhaseDFixtures.D, PhaseDFixtures.E, PhaseDFixtures.N);
        var synthA = DeterministicSynthDeriver.Sign(
            DeterministicSynthDeriver.Derive(request, motifA, orchA),
            PhaseDFixtures.D, PhaseDFixtures.E, PhaseDFixtures.N);
        var synthB = DeterministicSynthDeriver.Sign(
            DeterministicSynthDeriver.Derive(request, motifB, orchB),
            PhaseDFixtures.D, PhaseDFixtures.E, PhaseDFixtures.N);

        motifA.MotifHashBlake2b.Should().NotBe(motifB.MotifHashBlake2b);
        harmA.HarmonicHashBlake2b.Should().NotBe(harmB.HarmonicHashBlake2b);
        orchA.OrchestrationHashBlake2b.Should().NotBe(orchB.OrchestrationHashBlake2b);
        synthA.PcmBytesHashBlake2b.Should().NotBe(synthB.PcmBytesHashBlake2b);
        synthA.SynthReceiptHashBlake2b.Should().NotBe(synthB.SynthReceiptHashBlake2b);

        // Mode flips with dominant emotion.
        harmA.ModeName.Should().Be("major");
        harmB.ModeName.Should().Be("locrian");
    }

    [Fact]
    public void Reason_trace_namespaces_are_locked()
    {
        MotifEngineDeriver.Ns.Should().Be("cinema.music.motif");
        HarmonicEngineDeriver.Ns.Should().Be("cinema.music.harmonic");
        OrchestrationEngineDeriver.Ns.Should().Be("cinema.music.orchestration");
        DeterministicSynthDeriver.Ns.Should().Be("cinema.music.synth");

        MotifEngineDeriver.Reason("xyz").Should().Be("cinema.music.motif|xyz");
        HarmonicEngineDeriver.Reason("xyz").Should().Be("cinema.music.harmonic|xyz");
        OrchestrationEngineDeriver.Reason("xyz").Should().Be("cinema.music.orchestration|xyz");
        DeterministicSynthDeriver.Reason("xyz").Should().Be("cinema.music.synth|xyz");
    }
}
