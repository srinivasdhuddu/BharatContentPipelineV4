// Phase D - OrchestrationEngine deriver tests.

using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1.AdaptiveMusic;
using SharedLibrary.Intelligence.Ens.V1;
using Xunit;

namespace IntegrationTests.Cinema.AdaptiveMusic;

public class OrchestrationEngineDeriverTests
{
    private static OrchestrationEngineReceipt BuildSigned(EnsEmotionalTensor tensor)
    {
        var request = PhaseDFixtures.SignedRequest();
        var plan = PhaseDFixtures.SignedPlan(tensor);
        var motif = MotifEngineDeriver.Sign(
            MotifEngineDeriver.Derive(request, tensor, "embodiment_krishna", "Hero", seed: 7),
            PhaseDFixtures.D, PhaseDFixtures.E, PhaseDFixtures.N);
        var harmonic = HarmonicEngineDeriver.Sign(
            HarmonicEngineDeriver.Derive(request, tensor, plan, motif),
            PhaseDFixtures.D, PhaseDFixtures.E, PhaseDFixtures.N);
        return OrchestrationEngineDeriver.Sign(
            OrchestrationEngineDeriver.Derive(request, tensor, motif, harmonic),
            PhaseDFixtures.D, PhaseDFixtures.E, PhaseDFixtures.N);
    }

    [Fact]
    public void Sign_then_Verify_roundtrip_succeeds()
    {
        var signed = BuildSigned(PhaseDFixtures.SignedTensor());
        OrchestrationEngineDeriver.Verify(signed, PhaseDFixtures.E, PhaseDFixtures.N).Should().BeTrue();
        signed.OrchestrationHashBlake2b.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void Tension_and_war_raise_percussion_and_tension_stem()
    {
        var calm = BuildSigned(PhaseDFixtures.SignedTensor(tension: 0.05, warPressure: 0.05, fear: 0.05));
        var war  = BuildSigned(PhaseDFixtures.SignedTensor(tension: 0.95, warPressure: 0.95, fear: 0.95));

        war.PercussionGain.Should().BeGreaterThan(calm.PercussionGain);
        war.TensionStemGain.Should().BeGreaterThan(calm.TensionStemGain);
    }

    [Fact]
    public void Hope_and_awe_raise_melody_gain()
    {
        var low  = BuildSigned(PhaseDFixtures.SignedTensor(hope: 0.05, awe: 0.05));
        var high = BuildSigned(PhaseDFixtures.SignedTensor(hope: 0.95, awe: 0.95));

        high.MelodyGain.Should().BeGreaterThan(low.MelodyGain);
    }

    [Fact]
    public void Intimacy_and_divinity_raise_ambient_gain()
    {
        var low  = BuildSigned(PhaseDFixtures.SignedTensor(intimacy: 0.05, divinity: 0.05));
        var high = BuildSigned(PhaseDFixtures.SignedTensor(intimacy: 0.95, divinity: 0.95));

        high.AmbientGain.Should().BeGreaterThan(low.AmbientGain);
    }

    [Fact]
    public void Calm_tensor_yields_high_silence_ratio()
    {
        var calm = BuildSigned(PhaseDFixtures.SignedTensor(tension: 0.0, warPressure: 0.0, grief: 0.0));
        var war  = BuildSigned(PhaseDFixtures.SignedTensor(tension: 1.0, warPressure: 1.0, grief: 1.0));

        calm.SilenceRatio.Should().BeApproximately(1.0, 1e-6);
        war.SilenceRatio.Should().BeApproximately(0.0, 1e-6);
    }
}
