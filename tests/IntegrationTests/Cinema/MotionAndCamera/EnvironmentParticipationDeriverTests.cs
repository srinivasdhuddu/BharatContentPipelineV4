// Phase C - EnvironmentParticipationDeriver tests.

using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1.MotionAndCamera;
using Xunit;
using static IntegrationTests.Cinema.MotionAndCamera.PhaseCFixtures;

namespace IntegrationTests.Cinema.MotionAndCamera;

[Trait("Phase", "Cinema-C-EnvParticipation")]
public sealed class EnvironmentParticipationDeriverTests
{
    [Fact]
    public void Derive_Sign_Verify_Roundtrip()
    {
        var req = SignedRequest();
        var tensor = SignedTensor();
        var plan = SignedPlan(tensor);
        var signed = EnvironmentParticipationDeriver.Sign(
            EnvironmentParticipationDeriver.Derive(req, tensor, plan, "shot-env"), D, E, N);

        EnvironmentParticipationDeriver.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact]
    public void Tension_And_WarPressure_Drive_Wind()
    {
        var req = SignedRequest();
        var calm = SignedTensor(tension: 0.0, warPressure: 0.0);
        var stormy = SignedTensor(tension: 0.9, warPressure: 0.8);
        var a = EnvironmentParticipationDeriver.Derive(req, calm, SignedPlan(calm), "s");
        var b = EnvironmentParticipationDeriver.Derive(req, stormy, SignedPlan(stormy), "s");

        b.WindBias.Should().BeGreaterThan(a.WindBias);
    }

    [Fact]
    public void Grief_And_Fear_Drive_Fog()
    {
        var req = SignedRequest();
        var clear = SignedTensor(grief: 0.0, fear: 0.0);
        var heavy = SignedTensor(grief: 0.9, fear: 0.6);
        var a = EnvironmentParticipationDeriver.Derive(req, clear, SignedPlan(clear), "s");
        var b = EnvironmentParticipationDeriver.Derive(req, heavy, SignedPlan(heavy), "s");

        b.FogBias.Should().BeGreaterThan(a.FogBias);
    }

    [Fact]
    public void Divinity_And_Hope_Drive_Light()
    {
        var req = SignedRequest();
        var dark = SignedTensor(divinity: 0.0, hope: 0.0);
        var radiant = SignedTensor(divinity: 0.9, hope: 0.8);
        var a = EnvironmentParticipationDeriver.Derive(req, dark, SignedPlan(dark), "s");
        var b = EnvironmentParticipationDeriver.Derive(req, radiant, SignedPlan(radiant), "s");

        b.LightBias.Should().BeGreaterThan(a.LightBias);
    }

    [Fact]
    public void Each_Env_Axis_Driven_By_Exactly_Two_Emotion_Axes()
    {
        // DoD: MEI basic — env reacts to 2 emotional axes only.
        // Wind = tension*0.7 + warPressure*0.3 => varying intimacy/awe must NOT shift wind.
        var req = SignedRequest();
        var baseT = SignedTensor(tension: 0.5, warPressure: 0.5, grief: 0.5, fear: 0.5,
                                 divinity: 0.5, hope: 0.5, intimacy: 0.0, awe: 0.0);
        var swap  = SignedTensor(tension: 0.5, warPressure: 0.5, grief: 0.5, fear: 0.5,
                                 divinity: 0.5, hope: 0.5, intimacy: 1.0, awe: 1.0);
        var a = EnvironmentParticipationDeriver.Derive(req, baseT, SignedPlan(baseT), "s");
        var b = EnvironmentParticipationDeriver.Derive(req, swap,  SignedPlan(swap),  "s");

        a.WindBias.Should().Be(b.WindBias);
        a.FogBias.Should().Be(b.FogBias);
        a.LightBias.Should().Be(b.LightBias);
    }
}
