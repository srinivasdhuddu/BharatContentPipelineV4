// Phase D - HarmonicEngine deriver tests.

using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1.AdaptiveMusic;
using Xunit;

namespace IntegrationTests.Cinema.AdaptiveMusic;

public class HarmonicEngineDeriverTests
{
    private static (HarmonicEngineReceipt signed, MotifEngineReceipt motif) BuildSigned(
        SharedLibrary.Intelligence.Ens.V1.EnsEmotionalTensor tensor)
    {
        var request = PhaseDFixtures.SignedRequest();
        var plan = PhaseDFixtures.SignedPlan(tensor);
        var motif = MotifEngineDeriver.Sign(
            MotifEngineDeriver.Derive(request, tensor, "embodiment_krishna", "Hero", seed: 7),
            PhaseDFixtures.D, PhaseDFixtures.E, PhaseDFixtures.N);
        var draft = HarmonicEngineDeriver.Derive(request, tensor, plan, motif);
        var signed = HarmonicEngineDeriver.Sign(draft, PhaseDFixtures.D, PhaseDFixtures.E, PhaseDFixtures.N);
        return (signed, motif);
    }

    [Fact]
    public void Sign_then_Verify_roundtrip_succeeds()
    {
        var tensor = PhaseDFixtures.SignedTensor();
        var (signed, motif) = BuildSigned(tensor);

        HarmonicEngineDeriver.Verify(signed, PhaseDFixtures.E, PhaseDFixtures.N).Should().BeTrue();
        signed.SourceMotifHashBlake2b.Should().Be(motif.MotifHashBlake2b);
        signed.SourceTensorHashBlake2b.Should().Be(tensor.TensorHashBlake2b);
    }

    [Fact]
    public void Divinity_dominant_tensor_picks_major_progression()
    {
        var t = PhaseDFixtures.SignedTensor(divinity: 0.95, grief: 0.1, fear: 0.1, warPressure: 0.1);
        var (signed, _) = BuildSigned(t);
        signed.ModeName.Should().Be("major");
        signed.ChordProgressionCsv.Should().Be("I-IV-V-I");
        signed.KeyShiftSemitones.Should().BeGreaterThan(0);
    }

    [Fact]
    public void Grief_dominant_tensor_picks_minor_progression()
    {
        var t = PhaseDFixtures.SignedTensor(divinity: 0.1, grief: 0.95, fear: 0.1, warPressure: 0.1);
        var (signed, _) = BuildSigned(t);
        signed.ModeName.Should().Be("minor");
        signed.ChordProgressionCsv.Should().StartWith("i-");
        signed.KeyShiftSemitones.Should().BeLessThan(0);
    }

    [Fact]
    public void War_dominant_tensor_picks_locrian()
    {
        var t = PhaseDFixtures.SignedTensor(divinity: 0.1, grief: 0.1, fear: 0.1, warPressure: 0.95, tension: 0.95);
        var (signed, _) = BuildSigned(t);
        signed.ModeName.Should().Be("locrian");
        signed.Dissonance.Should().BeGreaterThan(0.8);
    }

    [Fact]
    public void Neutral_tensor_defaults_to_dorian()
    {
        // All axes at 0.5 -> nothing wins, falls through to dorian.
        var t = PhaseDFixtures.SignedTensor();
        var (signed, _) = BuildSigned(t);
        signed.ModeName.Should().Be("dorian");
        signed.KeyShiftSemitones.Should().Be(0);
    }

    [Fact]
    public void Tampered_dissonance_breaks_verify()
    {
        var t = PhaseDFixtures.SignedTensor(warPressure: 0.9, tension: 0.9);
        var (signed, _) = BuildSigned(t);
        var tampered = signed with { Dissonance = 0.0 };
        HarmonicEngineDeriver.Verify(tampered, PhaseDFixtures.E, PhaseDFixtures.N).Should().BeFalse();
    }
}
