// E15.T3 — Reward model evaluator (KAN-270).

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Taste.V1.Evaluator;
using SharedLibrary.Intelligence.Taste.V1.Input;
using SharedLibrary.Intelligence.Taste.V1.Weights;
using Xunit;

namespace IntegrationTests.Taste;

[Trait("Phase", "Real-Taste-T3")]
public sealed class TasteEvaluatorTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TasteWeightVector SignedWeights() =>
        TasteWeightVectorSigner.Sign(
            TasteWeightVectorSigner.Assemble("v1.0.0", ImmutableArray.Create(
                new TasteAxisWeight("rasa.shanta", 300_000L),
                new TasteAxisWeight("rasa.veera", 500_000L),
                new TasteAxisWeight("rasa.karuna", 200_000L))),
            D, E, N);

    private static TasteScoreInput SignedInput(string rcpt = "rcpt-1") =>
        TasteScoreInputSigner.Sign(
            TasteScoreInputSigner.Assemble(rcpt, ImmutableArray.Create(
                new AxisScore("rasa.shanta", 800_000L),
                new AxisScore("rasa.veera", 600_000L),
                new AxisScore("rasa.karuna", 400_000L))),
            D, E, N);

    [Fact]
    public void Reward_Linear_Sum_Correct()
    {
        var eval = TasteEvaluator.Evaluate(SignedWeights(), SignedInput(), D, E, N);
        // 300_000*800_000/1M + 500_000*600_000/1M + 200_000*400_000/1M
        // = 240_000 + 300_000 + 80_000 = 620_000
        eval.RewardMicro.Should().Be(620_000L);
        TasteEvaluator.Verify(eval, E, N).Should().BeTrue();
    }

    [Fact]
    public void Counterfactual_Identifies_Top_And_Bottom()
    {
        var eval = TasteEvaluator.Evaluate(SignedWeights(), SignedInput(), D, E, N);
        eval.CounterfactualReason.Should().StartWith("cinema.taste.evaluator|reward:620000|");
        eval.CounterfactualReason.Should().Contain("top:rasa.veera/300000");
        eval.CounterfactualReason.Should().Contain("bot:rasa.karuna/80000");
    }

    [Fact]
    public void Determinism_Two_Runs_Same_Hash()
    {
        var a = TasteEvaluator.Evaluate(SignedWeights(), SignedInput(), D, E, N);
        var b = TasteEvaluator.Evaluate(SignedWeights(), SignedInput(), D, E, N);
        a.EvaluationHashBlake2b.Should().Be(b.EvaluationHashBlake2b);
    }

    [Fact]
    public void Different_Input_Different_Hash()
    {
        var a = TasteEvaluator.Evaluate(SignedWeights(), SignedInput("rcpt-A"), D, E, N);
        var b = TasteEvaluator.Evaluate(SignedWeights(), SignedInput("rcpt-B"), D, E, N);
        a.EvaluationHashBlake2b.Should().NotBe(b.EvaluationHashBlake2b);
    }

    [Fact]
    public void Refuses_Unsigned_Weights()
    {
        var w = TasteWeightVectorSigner.Assemble("v1", ImmutableArray.Create(new TasteAxisWeight("a", 1)));
        Action act = () => TasteEvaluator.Evaluate(w, SignedInput(), D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.taste.evaluator|weights-unsigned");
    }

    [Fact]
    public void Refuses_Unsigned_Input()
    {
        var i = TasteScoreInputSigner.Assemble("r", ImmutableArray.Create(
            new AxisScore("rasa.shanta", 1), new AxisScore("rasa.veera", 1), new AxisScore("rasa.karuna", 1)));
        Action act = () => TasteEvaluator.Evaluate(SignedWeights(), i, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.taste.evaluator|input-unsigned");
    }

    [Fact]
    public void Refuses_Axis_Coverage_Mismatch_Missing_Axis()
    {
        var i = TasteScoreInputSigner.Sign(
            TasteScoreInputSigner.Assemble("r", ImmutableArray.Create(
                new AxisScore("rasa.shanta", 1), new AxisScore("rasa.veera", 1))),
            D, E, N);
        Action act = () => TasteEvaluator.Evaluate(SignedWeights(), i, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.taste.evaluator|axis-coverage-mismatch");
    }

    [Fact]
    public void Refuses_Axis_Coverage_Mismatch_Extra_Axis()
    {
        var i = TasteScoreInputSigner.Sign(
            TasteScoreInputSigner.Assemble("r", ImmutableArray.Create(
                new AxisScore("rasa.shanta", 1),
                new AxisScore("rasa.veera", 1),
                new AxisScore("rasa.karuna", 1),
                new AxisScore("rasa.extra", 1))),
            D, E, N);
        Action act = () => TasteEvaluator.Evaluate(SignedWeights(), i, D, E, N);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.taste.evaluator|axis-coverage-mismatch");
    }

    [Fact]
    public void Tamper_Reward_Breaks_Verify()
    {
        var e = TasteEvaluator.Evaluate(SignedWeights(), SignedInput(), D, E, N);
        TasteEvaluator.Verify(e with { RewardMicro = e.RewardMicro + 1 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Different_Weights_Different_Reward()
    {
        var w2 = TasteWeightVectorSigner.Sign(
            TasteWeightVectorSigner.Assemble("v1.0.0", ImmutableArray.Create(
                new TasteAxisWeight("rasa.shanta", 1_000_000L),
                new TasteAxisWeight("rasa.veera", 0L),
                new TasteAxisWeight("rasa.karuna", 0L))),
            D, E, N);
        var a = TasteEvaluator.Evaluate(SignedWeights(), SignedInput(), D, E, N);
        var b = TasteEvaluator.Evaluate(w2, SignedInput(), D, E, N);
        a.RewardMicro.Should().NotBe(b.RewardMicro);
        b.RewardMicro.Should().Be(800_000L);
    }

    [Fact]
    public void Eval_Binds_To_Weights_And_Input_Hashes()
    {
        var w = SignedWeights();
        var i = SignedInput();
        var e = TasteEvaluator.Evaluate(w, i, D, E, N);
        e.WeightsHashBlake2b.Should().Be(w.WeightsHashBlake2b);
        e.InputHashBlake2b.Should().Be(i.InputHashBlake2b);
    }
}
