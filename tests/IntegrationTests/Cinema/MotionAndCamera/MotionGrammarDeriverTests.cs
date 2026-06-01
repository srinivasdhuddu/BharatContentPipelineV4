// Phase C - MotionGrammarDeriver tests.

using System;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.V1.MotionAndCamera;
using SharedLibrary.Intelligence.Sml.V1;
using Xunit;
using static IntegrationTests.Cinema.MotionAndCamera.PhaseCFixtures;

namespace IntegrationTests.Cinema.MotionAndCamera;

[Trait("Phase", "Cinema-C-MotionGrammar")]
public sealed class MotionGrammarDeriverTests
{
    [Fact]
    public void Derive_Then_Sign_Verifies()
    {
        var req = SignedRequest();
        var tensor = SignedTensor();
        var plan = SignedPlan(tensor);

        var receipt = MotionGrammarDeriver.Derive(req, tensor, plan, "shot-001", "embodiment_krishna", ArchetypeKind.Hero);
        var signed = MotionGrammarDeriver.Sign(receipt, D, E, N);

        MotionGrammarDeriver.Verify(signed, E, N).Should().BeTrue();
        signed.SourceTensorHashBlake2b.Should().Be(tensor.TensorHashBlake2b);
        signed.SourcePlanHashBlake2b.Should().Be(plan.PlanHashBlake2b);
        signed.SourceRequestHashBlake2b.Should().Be(req.RequestHashBlake2b);
    }

    [Fact]
    public void High_Grief_Tensor_Raises_Hesitation()
    {
        var req = SignedRequest();
        var calm = SignedTensor(grief: 0.0, fear: 0.0);
        var grief = SignedTensor(grief: 0.9, fear: 0.6);

        var calmReceipt = MotionGrammarDeriver.Derive(req, calm, SignedPlan(calm), "shot-x", "e", ArchetypeKind.Hero);
        var griefReceipt = MotionGrammarDeriver.Derive(req, grief, SignedPlan(grief), "shot-x", "e", ArchetypeKind.Hero);

        griefReceipt.Hesitation.Should().BeGreaterThan(calmReceipt.Hesitation);
    }

    [Fact]
    public void High_Fear_Raises_MicroTremor()
    {
        var req = SignedRequest();
        var calm = SignedTensor(fear: 0.0, tension: 0.0);
        var afraid = SignedTensor(fear: 0.9, tension: 0.5);

        var a = MotionGrammarDeriver.Derive(req, calm, SignedPlan(calm), "shot-y", "e", ArchetypeKind.Neutral);
        var b = MotionGrammarDeriver.Derive(req, afraid, SignedPlan(afraid), "shot-y", "e", ArchetypeKind.Neutral);

        b.MicroTremor.Should().BeGreaterThan(a.MicroTremor);
    }

    [Fact]
    public void Calm_Tensor_Lengthens_Breath_Rhythm()
    {
        var req = SignedRequest();
        var calm = SignedTensor(tension: 0.0, warPressure: 0.0);
        var stressed = SignedTensor(tension: 0.9, warPressure: 0.9);

        var a = MotionGrammarDeriver.Derive(req, calm, SignedPlan(calm), "shot-z", "e", ArchetypeKind.Neutral);
        var b = MotionGrammarDeriver.Derive(req, stressed, SignedPlan(stressed), "shot-z", "e", ArchetypeKind.Neutral);

        a.BreathRhythm.Should().BeGreaterThan(b.BreathRhythm);
    }

    [Fact]
    public void Archetype_Drives_Base_Curves()
    {
        var req = SignedRequest();
        var tensor = SignedTensor();
        var plan = SignedPlan(tensor);

        var hero = MotionGrammarDeriver.Derive(req, tensor, plan, "s", "e", ArchetypeKind.Hero);
        var villain = MotionGrammarDeriver.Derive(req, tensor, plan, "s", "e", ArchetypeKind.Villain);

        hero.CircularPathBias.Should().BeGreaterThan(villain.CircularPathBias);
        villain.InterruptionFrequency.Should().BeGreaterThan(hero.InterruptionFrequency);
    }

    [Fact]
    public void Tampered_Hesitation_Breaks_Verify()
    {
        var req = SignedRequest();
        var tensor = SignedTensor();
        var plan = SignedPlan(tensor);
        var signed = MotionGrammarDeriver.Sign(
            MotionGrammarDeriver.Derive(req, tensor, plan, "s", "e", ArchetypeKind.Hero), D, E, N);

        MotionGrammarDeriver.Verify(signed with { Hesitation = 0.99 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Refuses_Unsigned_Tensor()
    {
        var req = SignedRequest();
        var tensor = SignedTensor();
        var plan = SignedPlan(tensor);
        var unsigned = tensor with { TensorHashBlake2b = "" };
        Action a = () => MotionGrammarDeriver.Derive(req, unsigned, plan, "s", "e", ArchetypeKind.Hero);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.motion.grammar|tensor-unsigned");
    }
}
