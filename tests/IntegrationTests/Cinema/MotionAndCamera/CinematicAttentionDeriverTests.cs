// Phase C - CinematicAttentionDeriver tests.

using System;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1.MotionAndCamera;
using Xunit;
using static IntegrationTests.Cinema.MotionAndCamera.PhaseCFixtures;

namespace IntegrationTests.Cinema.MotionAndCamera;

[Trait("Phase", "Cinema-C-CameraIntent")]
public sealed class CinematicAttentionDeriverTests
{
    [Fact]
    public void Derive_Sign_Verify_Roundtrip()
    {
        var req = SignedRequest();
        var tensor = SignedTensor();
        var plan = SignedPlan(tensor);
        var signed = CinematicAttentionDeriver.Sign(
            CinematicAttentionDeriver.Derive(req, tensor, plan, "shot-001"), D, E, N);

        CinematicAttentionDeriver.Verify(signed, E, N).Should().BeTrue();
        signed.SourceTensorHashBlake2b.Should().Be(tensor.TensorHashBlake2b);
        signed.SourcePlanHashBlake2b.Should().Be(plan.PlanHashBlake2b);
    }

    [Fact]
    public void High_Intimacy_Tightens_Framing()
    {
        var req = SignedRequest();
        var distant = SignedTensor(intimacy: 0.0, grief: 0.0);
        var close = SignedTensor(intimacy: 0.9, grief: 0.5);
        var a = CinematicAttentionDeriver.Derive(req, distant, SignedPlan(distant), "s");
        var b = CinematicAttentionDeriver.Derive(req, close,   SignedPlan(close),   "s");

        b.FramingTightness.Should().BeGreaterThan(a.FramingTightness);
    }

    [Fact]
    public void High_Tension_Speeds_Pacing_And_Shrinks_Dwell()
    {
        var req = SignedRequest();
        var calm = SignedTensor(tension: 0.0, warPressure: 0.0);
        var tense = SignedTensor(tension: 0.9, warPressure: 0.6);
        var a = CinematicAttentionDeriver.Derive(req, calm, SignedPlan(calm), "s");
        var b = CinematicAttentionDeriver.Derive(req, tense, SignedPlan(tense), "s");

        b.PacingTempo.Should().BeGreaterThan(a.PacingTempo);
        b.DwellRatio.Should().BeLessThan(a.DwellRatio);
    }

    [Fact]
    public void Divinity_Pushes_Vertical_Up_Grief_Pulls_Down()
    {
        var req = SignedRequest();
        var divine = SignedTensor(divinity: 1.0, grief: 0.0);
        var grieving = SignedTensor(divinity: 0.0, grief: 1.0);
        var a = CinematicAttentionDeriver.Derive(req, divine, SignedPlan(divine), "s");
        var b = CinematicAttentionDeriver.Derive(req, grieving, SignedPlan(grieving), "s");

        a.VerticalIntent.Should().BeGreaterThan(0);
        b.VerticalIntent.Should().BeLessThan(0);
    }

    [Fact]
    public void Outputs_Stay_In_Valid_Ranges()
    {
        var req = SignedRequest();
        var tensor = SignedTensor(tension: 1.0, warPressure: 1.0, divinity: 1.0, grief: 1.0,
                                  intimacy: 1.0, awe: 1.0, fear: 1.0, hope: 1.0);
        var receipt = CinematicAttentionDeriver.Derive(req, tensor, SignedPlan(tensor), "s");

        receipt.FramingTightness.Should().BeInRange(0.0, 1.0);
        receipt.LensFocalNorm.Should().BeInRange(0.0, 1.0);
        receipt.PacingTempo.Should().BeInRange(0.0, 1.0);
        receipt.DwellRatio.Should().BeInRange(0.0, 1.0);
        receipt.VerticalIntent.Should().BeInRange(-1.0, 1.0);
    }

    [Fact]
    public void Tampered_Tensor_Hash_Breaks_Verify()
    {
        var req = SignedRequest();
        var tensor = SignedTensor();
        var plan = SignedPlan(tensor);
        var signed = CinematicAttentionDeriver.Sign(
            CinematicAttentionDeriver.Derive(req, tensor, plan, "s"), D, E, N);

        CinematicAttentionDeriver.Verify(
            signed with { SourceTensorHashBlake2b = new string('0', 64) }, E, N).Should().BeFalse();
    }
}
