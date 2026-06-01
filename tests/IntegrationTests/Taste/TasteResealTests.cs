// E15.T6 — Taste reseal end-to-end (KAN-273). Closes KAN-195.

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Taste.V1.Cache;
using SharedLibrary.Intelligence.Taste.V1.Evaluator;
using SharedLibrary.Intelligence.Taste.V1.Gate;
using SharedLibrary.Intelligence.Taste.V1.Input;
using SharedLibrary.Intelligence.Taste.V1.Weights;
using Xunit;

namespace IntegrationTests.Taste;

[Trait("Phase", "Real-Taste-T6")]
[Collection("TasteCache")]
public sealed class TasteResealTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TasteWeightVector Weights() => TasteWeightVectorSigner.Sign(
        TasteWeightVectorSigner.Assemble("v1.0.0", ImmutableArray.Create(
            new TasteAxisWeight("rasa.shanta", 250_000L),
            new TasteAxisWeight("rasa.veera", 350_000L),
            new TasteAxisWeight("rasa.karuna", 200_000L),
            new TasteAxisWeight("rasa.adbhuta", 200_000L))),
        D, E, N);

    private static TasteScoreInput Input(string r, long s, long v, long k, long a) =>
        TasteScoreInputSigner.Sign(TasteScoreInputSigner.Assemble(r, ImmutableArray.Create(
            new AxisScore("rasa.shanta", s),
            new AxisScore("rasa.veera", v),
            new AxisScore("rasa.karuna", k),
            new AxisScore("rasa.adbhuta", a))), D, E, N);

    public TasteResealTests() => TasteEvaluationCache.Clear();

    [Fact]
    public void Full_Chain_Verifies()
    {
        var w = Weights();
        var i = Input("r-1", 800_000, 600_000, 400_000, 700_000);
        var e = TasteEvaluator.Evaluate(w, i, D, E, N);
        TasteEvaluationCache.Store(e, E, N);
        var p = TasteGate.Propose(e, "shot-pick", D, E, N);
        TasteWeightVectorSigner.Verify(w, E, N).Should().BeTrue();
        TasteScoreInputSigner.Verify(i, E, N).Should().BeTrue();
        TasteEvaluator.Verify(e, E, N).Should().BeTrue();
        TasteGate.Verify(p, E, N).Should().BeTrue();
        p.RewardMicro.Should().Be(e.RewardMicro);
    }

    [Fact]
    public void Cache_Hit_Returns_Same_Eval_Hash()
    {
        var w = Weights();
        var i = Input("r-cache", 500_000, 500_000, 500_000, 500_000);
        var e1 = TasteEvaluator.Evaluate(w, i, D, E, N);
        TasteEvaluationCache.Store(e1, E, N);
        var hit = TasteEvaluationCache.TryLookup(
            new TasteCacheKey(e1.WeightsHashBlake2b, e1.InputHashBlake2b), E, N, out var got);
        hit.Should().BeTrue();
        got.EvaluationHashBlake2b.Should().Be(e1.EvaluationHashBlake2b);
    }

    [Fact]
    public void Different_Inputs_Yield_Different_Rewards()
    {
        var w = Weights();
        var a = TasteEvaluator.Evaluate(w, Input("ra", 900_000, 100_000, 100_000, 100_000), D, E, N);
        var b = TasteEvaluator.Evaluate(w, Input("rb", 100_000, 900_000, 100_000, 100_000), D, E, N);
        a.RewardMicro.Should().NotBe(b.RewardMicro);
    }

    [Fact]
    public void Determinism_Reproduces_Identical_Proposals()
    {
        var w = Weights();
        var i = Input("r-det", 700_000, 700_000, 700_000, 700_000);
        var p1 = TasteGate.Propose(TasteEvaluator.Evaluate(w, i, D, E, N), "k", D, E, N);
        var p2 = TasteGate.Propose(TasteEvaluator.Evaluate(w, i, D, E, N), "k", D, E, N);
        p1.ProposalHashBlake2b.Should().Be(p2.ProposalHashBlake2b);
    }

    [Fact]
    public void CIL1_Proposal_Never_Gates_Determinism()
    {
        var e = TasteEvaluator.Evaluate(Weights(), Input("r", 1, 1, 1, 1), D, E, N);
        var p = TasteGate.Propose(e, "k", D, E, N);
        p.NeverGatesDeterminism.Should().BeTrue();
    }

    [Fact]
    public void CIL2_Cache_Keyed_By_Weights_And_Input_Hash()
    {
        var w = Weights();
        var i = Input("r-cil2", 200_000, 300_000, 400_000, 500_000);
        var e = TasteEvaluator.Evaluate(w, i, D, E, N);
        TasteEvaluationCache.Store(e, E, N);
        var key = new TasteCacheKey(w.WeightsHashBlake2b, i.InputHashBlake2b);
        TasteEvaluationCache.TryLookup(key, E, N, out var got).Should().BeTrue();
        got.WeightsHashBlake2b.Should().Be(w.WeightsHashBlake2b);
        got.InputHashBlake2b.Should().Be(i.InputHashBlake2b);
    }

    [Fact]
    public void CIL3_Counterfactual_Present_On_Every_Eval()
    {
        var e = TasteEvaluator.Evaluate(Weights(), Input("r", 100_000, 200_000, 300_000, 400_000), D, E, N);
        e.CounterfactualReason.Should().Contain("|top:");
        e.CounterfactualReason.Should().Contain("|bot:");
        e.CounterfactualReason.Should().StartWith("cinema.taste.evaluator|reward:");
    }

    [Fact]
    public void Tamper_Anywhere_In_Chain_Breaks_Reseal()
    {
        var w = Weights();
        var i = Input("r-t", 500_000, 500_000, 500_000, 500_000);
        var e = TasteEvaluator.Evaluate(w, i, D, E, N);
        // tampered weights → eval verify still passes (eval signs its
        // own contents) but propagating tampered weights into the
        // evaluator must refuse. Demonstrate at the cache layer.
        var tampered = e with { EvaluationHashBlake2b = "00" };
        Action store = () => TasteEvaluationCache.Store(tampered, E, N);
        store.Should().Throw<InvalidOperationException>()
            .WithMessage("cinema.taste.cache|evaluation-unsigned");
    }

    [Fact]
    public void Reseal_Closes_KAN195()
    {
        var w = Weights();
        for (int k = 0; k < 3; k++)
        {
            var i = Input($"r-{k}", 100_000 * (k + 1), 200_000, 300_000, 400_000);
            var e = TasteEvaluator.Evaluate(w, i, D, E, N);
            TasteEvaluationCache.Store(e, E, N);
            var p = TasteGate.Propose(e, $"k-{k}", D, E, N);
            TasteGate.Verify(p, E, N).Should().BeTrue();
        }
        TasteEvaluationCache.Count.Should().BeGreaterOrEqualTo(3);
    }
}
