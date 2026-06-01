// Phase D - MotifEngine deriver tests.

using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1.AdaptiveMusic;
using SharedLibrary.Intelligence.Ens.V1;
using Xunit;

namespace IntegrationTests.Cinema.AdaptiveMusic;

public class MotifEngineDeriverTests
{
    [Fact]
    public void Sign_then_Verify_roundtrip_succeeds()
    {
        var request = PhaseDFixtures.SignedRequest();
        var tensor = PhaseDFixtures.SignedTensor();
        var draft = MotifEngineDeriver.Derive(request, tensor, "embodiment_krishna", "Hero", seed: 7);
        var signed = MotifEngineDeriver.Sign(draft, PhaseDFixtures.D, PhaseDFixtures.E, PhaseDFixtures.N);

        signed.MotifHashBlake2b.Should().NotBeNullOrEmpty();
        signed.SignatureHex.Should().NotBeNullOrEmpty();
        MotifEngineDeriver.Verify(signed, PhaseDFixtures.E, PhaseDFixtures.N).Should().BeTrue();
        signed.SourceRequestHashBlake2b.Should().Be(request.RequestHashBlake2b);
        signed.SourceTensorHashBlake2b.Should().Be(tensor.TensorHashBlake2b);
        signed.IntervalsCsv.Split(',').Should().HaveCount(8);
        signed.RootMidi.Should().Be(60);
    }

    [Fact]
    public void Same_inputs_replay_to_same_motif()
    {
        var request = PhaseDFixtures.SignedRequest();
        var tensor = PhaseDFixtures.SignedTensor();
        var a = MotifEngineDeriver.Sign(
            MotifEngineDeriver.Derive(request, tensor, "embodiment_krishna", "Hero", seed: 7),
            PhaseDFixtures.D, PhaseDFixtures.E, PhaseDFixtures.N);
        var b = MotifEngineDeriver.Sign(
            MotifEngineDeriver.Derive(request, tensor, "embodiment_krishna", "Hero", seed: 7),
            PhaseDFixtures.D, PhaseDFixtures.E, PhaseDFixtures.N);

        a.MotifHashBlake2b.Should().Be(b.MotifHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        a.IntervalsCsv.Should().Be(b.IntervalsCsv);
        a.TempoBpm.Should().Be(b.TempoBpm);
    }

    [Fact]
    public void Different_tensor_yields_different_intervals_and_tempo()
    {
        var request = PhaseDFixtures.SignedRequest();
        var calm = PhaseDFixtures.SignedTensor("beat_calm", tension: 0.0, warPressure: 0.0, divinity: 0.9);
        var war  = PhaseDFixtures.SignedTensor("beat_war",  tension: 0.95, warPressure: 0.95, fear: 0.9, divinity: 0.1);

        var mCalm = MotifEngineDeriver.Sign(
            MotifEngineDeriver.Derive(request, calm, "embodiment_krishna", "Hero", seed: 7),
            PhaseDFixtures.D, PhaseDFixtures.E, PhaseDFixtures.N);
        var mWar = MotifEngineDeriver.Sign(
            MotifEngineDeriver.Derive(request, war, "embodiment_arjuna", "Hero", seed: 7),
            PhaseDFixtures.D, PhaseDFixtures.E, PhaseDFixtures.N);

        mCalm.MotifHashBlake2b.Should().NotBe(mWar.MotifHashBlake2b);
        mCalm.IntervalsCsv.Should().NotBe(mWar.IntervalsCsv);
        mCalm.ScaleName.Should().Be("ionian");      // divinity dominant
        mWar.ScaleName.Should().Be("locrian");      // war dominant
        mWar.TempoBpm.Should().BeGreaterThan(mCalm.TempoBpm);
    }

    [Fact]
    public void Tempo_scales_into_60_to_180_bpm_band()
    {
        var request = PhaseDFixtures.SignedRequest();
        var low  = PhaseDFixtures.SignedTensor(tension: 0.0, warPressure: 0.0);
        var high = PhaseDFixtures.SignedTensor(tension: 1.0, warPressure: 1.0);

        var mLow  = MotifEngineDeriver.Derive(request, low,  "embodiment_krishna", "Hero", seed: 1);
        var mHigh = MotifEngineDeriver.Derive(request, high, "embodiment_krishna", "Hero", seed: 1);

        mLow.TempoBpm.Should().BeApproximately(60.0, 1e-6);
        mHigh.TempoBpm.Should().BeApproximately(180.0, 1e-6);
    }

    [Fact]
    public void Refuses_unsigned_tensor()
    {
        var request = PhaseDFixtures.SignedRequest();
        var unsigned = EnsEmotionalTensorSigner.Assemble("beat_x", 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);
        // no Sign() call -> TensorHashBlake2b empty
        var act = () => MotifEngineDeriver.Derive(request, unsigned, "embodiment_krishna", "Hero", 7);
        act.Should().Throw<System.InvalidOperationException>().WithMessage("cinema.music.motif*tensor-unsigned*");
    }

    [Fact]
    public void Tampered_intervals_break_verify()
    {
        var request = PhaseDFixtures.SignedRequest();
        var tensor = PhaseDFixtures.SignedTensor();
        var signed = MotifEngineDeriver.Sign(
            MotifEngineDeriver.Derive(request, tensor, "embodiment_krishna", "Hero", seed: 7),
            PhaseDFixtures.D, PhaseDFixtures.E, PhaseDFixtures.N);

        var tampered = signed with { IntervalsCsv = "0,0,0,0,0,0,0,0" };
        MotifEngineDeriver.Verify(tampered, PhaseDFixtures.E, PhaseDFixtures.N).Should().BeFalse();
    }
}


