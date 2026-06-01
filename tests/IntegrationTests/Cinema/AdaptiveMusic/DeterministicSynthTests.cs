// Phase D - DeterministicSynth tests. Audio-bytes-deterministic-on-replay
// gate per Phase D DoD section 5 (substitute for real FluidSynth wire).

using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1.AdaptiveMusic;
using SharedLibrary.Intelligence.Ens.V1;
using Xunit;

namespace IntegrationTests.Cinema.AdaptiveMusic;

public class DeterministicSynthTests
{
    private static DeterministicSynthReceipt BuildSigned(EnsEmotionalTensor tensor, int seed = 7)
    {
        var request = PhaseDFixtures.SignedRequest();
        var plan = PhaseDFixtures.SignedPlan(tensor);
        var motif = MotifEngineDeriver.Sign(
            MotifEngineDeriver.Derive(request, tensor, "embodiment_krishna", "Hero", seed),
            PhaseDFixtures.D, PhaseDFixtures.E, PhaseDFixtures.N);
        var harmonic = HarmonicEngineDeriver.Sign(
            HarmonicEngineDeriver.Derive(request, tensor, plan, motif),
            PhaseDFixtures.D, PhaseDFixtures.E, PhaseDFixtures.N);
        var orch = OrchestrationEngineDeriver.Sign(
            OrchestrationEngineDeriver.Derive(request, tensor, motif, harmonic),
            PhaseDFixtures.D, PhaseDFixtures.E, PhaseDFixtures.N);
        return DeterministicSynthDeriver.Sign(
            DeterministicSynthDeriver.Derive(request, motif, orch),
            PhaseDFixtures.D, PhaseDFixtures.E, PhaseDFixtures.N);
    }

    [Fact]
    public void Sign_then_Verify_roundtrip_succeeds()
    {
        var tensor = PhaseDFixtures.SignedTensor(hope: 0.8, awe: 0.8);
        var signed = BuildSigned(tensor);

        DeterministicSynthDeriver.Verify(signed, PhaseDFixtures.E, PhaseDFixtures.N).Should().BeTrue();
        signed.SampleRateHz.Should().Be(DeterministicSynthDeriver.SampleRateHz);
        signed.SampleCount.Should().Be(DeterministicSynthDeriver.SamplesPerNote * 8);
        signed.PcmBytesHashBlake2b.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void Audio_bytes_deterministic_on_replay()
    {
        var tensor = PhaseDFixtures.SignedTensor(hope: 0.8, awe: 0.8);
        var a = BuildSigned(tensor);
        var b = BuildSigned(tensor);

        a.PcmBytesHashBlake2b.Should().Be(b.PcmBytesHashBlake2b);
        a.SynthReceiptHashBlake2b.Should().Be(b.SynthReceiptHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Different_tensor_yields_different_audio_bytes()
    {
        var serene = BuildSigned(PhaseDFixtures.SignedTensor(divinity: 0.9, hope: 0.9, awe: 0.9));
        var war    = BuildSigned(PhaseDFixtures.SignedTensor(tension: 0.95, warPressure: 0.95, fear: 0.95, divinity: 0.05));

        serene.PcmBytesHashBlake2b.Should().NotBe(war.PcmBytesHashBlake2b);
        serene.SynthReceiptHashBlake2b.Should().NotBe(war.SynthReceiptHashBlake2b);
    }
}
