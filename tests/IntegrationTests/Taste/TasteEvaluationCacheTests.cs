// E15.T4 — Hash-keyed taste cache (KAN-271). CIL #2.

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Taste.V1.Cache;
using SharedLibrary.Intelligence.Taste.V1.Evaluator;
using SharedLibrary.Intelligence.Taste.V1.Input;
using SharedLibrary.Intelligence.Taste.V1.Weights;
using Xunit;

namespace IntegrationTests.Taste;

[Trait("Phase", "Real-Taste-T4")]
[Collection("TasteCache")]
public sealed class TasteEvaluationCacheTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TasteWeightVector W() => TasteWeightVectorSigner.Sign(
        TasteWeightVectorSigner.Assemble("v1", ImmutableArray.Create(
            new TasteAxisWeight("a", 500_000L), new TasteAxisWeight("b", 500_000L))), D, E, N);

    private static TasteScoreInput I(string r, long sa, long sb) => TasteScoreInputSigner.Sign(
        TasteScoreInputSigner.Assemble(r, ImmutableArray.Create(
            new AxisScore("a", sa), new AxisScore("b", sb))), D, E, N);

    public TasteEvaluationCacheTests() => TasteEvaluationCache.Clear();

    [Fact]
    public void Store_Then_Lookup_Returns_Same_Hash()
    {
        var eval = TasteEvaluator.Evaluate(W(), I("r1", 200_000, 800_000), D, E, N);
        TasteEvaluationCache.Store(eval, E, N);
        var key = new TasteCacheKey(eval.WeightsHashBlake2b, eval.InputHashBlake2b);
        var hit = TasteEvaluationCache.TryLookup(key, E, N, out var got);
        hit.Should().BeTrue();
        got.EvaluationHashBlake2b.Should().Be(eval.EvaluationHashBlake2b);
    }

    [Fact]
    public void Lookup_Miss_Returns_False()
    {
        var hit = TasteEvaluationCache.TryLookup(new TasteCacheKey("00", "00"), E, N, out _);
        hit.Should().BeFalse();
    }

    [Fact]
    public void Refuses_Store_Unsigned()
    {
        var eval = TasteEvaluator.Evaluate(W(), I("r", 1, 1), D, E, N);
        var tampered = eval with { SignatureHex = "" };
        Action a = () => TasteEvaluationCache.Store(tampered, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.taste.cache|evaluation-unsigned");
    }

    [Fact]
    public void Refuses_Store_Tampered_Reward()
    {
        var eval = TasteEvaluator.Evaluate(W(), I("r", 1, 1), D, E, N);
        Action a = () => TasteEvaluationCache.Store(eval with { RewardMicro = eval.RewardMicro + 1 }, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.taste.cache|evaluation-unsigned");
    }

    [Fact]
    public void Same_Weights_Same_Input_Hits_Cache()
    {
        var e1 = TasteEvaluator.Evaluate(W(), I("r", 100_000, 200_000), D, E, N);
        TasteEvaluationCache.Store(e1, E, N);
        var key = new TasteCacheKey(e1.WeightsHashBlake2b, e1.InputHashBlake2b);
        TasteEvaluationCache.TryLookup(key, E, N, out var got).Should().BeTrue();
        got.RewardMicro.Should().Be(e1.RewardMicro);
    }

    [Fact]
    public void Different_Input_Different_Key()
    {
        var a = TasteEvaluator.Evaluate(W(), I("r", 100_000, 200_000), D, E, N);
        var b = TasteEvaluator.Evaluate(W(), I("r", 100_001, 200_000), D, E, N);
        TasteEvaluationCache.Store(a, E, N);
        TasteEvaluationCache.Store(b, E, N);
        var ka = new TasteCacheKey(a.WeightsHashBlake2b, a.InputHashBlake2b);
        var kb = new TasteCacheKey(b.WeightsHashBlake2b, b.InputHashBlake2b);
        TasteEvaluationCache.TryLookup(ka, E, N, out var ga).Should().BeTrue();
        TasteEvaluationCache.TryLookup(kb, E, N, out var gb).Should().BeTrue();
        ga.EvaluationHashBlake2b.Should().NotBe(gb.EvaluationHashBlake2b);
    }

    [Fact]
    public void Lookup_Wrong_Key_Cannot_Hit_Different_Entry()
    {
        var a = TasteEvaluator.Evaluate(W(), I("r1", 100_000, 200_000), D, E, N);
        TasteEvaluationCache.Store(a, E, N);
        var fakeKey = new TasteCacheKey(a.WeightsHashBlake2b, "DEADBEEF");
        TasteEvaluationCache.TryLookup(fakeKey, E, N, out _).Should().BeFalse();
    }

    [Fact]
    public void Determinism_Lookup_Returns_Exact_Hash()
    {
        var a = TasteEvaluator.Evaluate(W(), I("r", 333_000, 444_000), D, E, N);
        var b = TasteEvaluator.Evaluate(W(), I("r", 333_000, 444_000), D, E, N);
        a.EvaluationHashBlake2b.Should().Be(b.EvaluationHashBlake2b);
        TasteEvaluationCache.Store(a, E, N);
        var key = new TasteCacheKey(a.WeightsHashBlake2b, a.InputHashBlake2b);
        TasteEvaluationCache.TryLookup(key, E, N, out var got).Should().BeTrue();
        got.EvaluationHashBlake2b.Should().Be(b.EvaluationHashBlake2b);
    }

    [Fact]
    public void Clear_Empties_Cache()
    {
        var a = TasteEvaluator.Evaluate(W(), I("r", 1, 1), D, E, N);
        TasteEvaluationCache.Store(a, E, N);
        TasteEvaluationCache.Count.Should().BeGreaterOrEqualTo(1);
        TasteEvaluationCache.Clear();
        TasteEvaluationCache.Count.Should().Be(0);
    }
}

[CollectionDefinition("TasteCache", DisableParallelization = true)]
public sealed class TasteCacheCollection { }
