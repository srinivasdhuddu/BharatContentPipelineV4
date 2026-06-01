// E9.T4 — Twin CIL#2 cache.

using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.TwinReal.V1.Cache;
using SharedLibrary.Intelligence.TwinReal.V1.Input;
using SharedLibrary.Intelligence.TwinReal.V1.Predictor;
using SharedLibrary.Intelligence.TwinReal.V1.Weights;
using Xunit;

namespace IntegrationTests.TwinReal;

[CollectionDefinition("TwinCache", DisableParallelization = true)]
public sealed class TwinCacheCollection { }

[Collection("TwinCache")]
[Trait("Phase", "Real-Twin-T4")]
public sealed class TwinPredictionCacheTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TwinWeights Wts() =>
        TwinWeightsSigner.Sign(TwinWeightsSigner.Assemble("w", 1L, ImmutableArray.Create(1L, 2L)), D, E, N);

    private static TwinInput Inp(long seed) =>
        TwinInputSigner.Sign(TwinInputSigner.Assemble("i", seed, ImmutableArray.Create(3L, 4L)), D, E, N);

    private static TwinCacheKey Key(long seed, TwinWeights w, TwinInput i) =>
        new(seed, w.WeightsHashBlake2b, i.InputHashBlake2b);

    public TwinPredictionCacheTests() => TwinPredictionCache.Clear();

    [Fact]
    public void Empty_TryGet_Miss()
    {
        var w = Wts(); var i = Inp(7L);
        TwinPredictionCache.TryGet(Key(7L, w, i), out _).Should().BeFalse();
        TwinPredictionCache.Count.Should().Be(0);
    }

    [Fact]
    public void Put_Then_Get_Returns_Identical()
    {
        var w = Wts(); var i = Inp(7L);
        var p = TwinPredictor.Predict(w, i, D, E, N);
        var k = Key(7L, w, i);
        TwinPredictionCache.Put(k, p);
        TwinPredictionCache.TryGet(k, out var got).Should().BeTrue();
        got.Should().Be(p);
    }

    [Fact]
    public void Different_Seed_Different_Slot()
    {
        var w = Wts(); var i = Inp(7L);
        var p = TwinPredictor.Predict(w, i, D, E, N);
        TwinPredictionCache.Put(Key(7L, w, i), p);
        TwinPredictionCache.TryGet(Key(8L, w, i), out _).Should().BeFalse();
    }

    [Fact]
    public void Different_Weights_Hash_Different_Slot()
    {
        var w = Wts(); var i = Inp(7L);
        TwinPredictionCache.Put(Key(7L, w, i), TwinPredictor.Predict(w, i, D, E, N));
        var other = new TwinCacheKey(7L, "deadbeef", i.InputHashBlake2b);
        TwinPredictionCache.TryGet(other, out _).Should().BeFalse();
    }

    [Fact]
    public void Different_Input_Hash_Different_Slot()
    {
        var w = Wts(); var i = Inp(7L);
        TwinPredictionCache.Put(Key(7L, w, i), TwinPredictor.Predict(w, i, D, E, N));
        var other = new TwinCacheKey(7L, w.WeightsHashBlake2b, "deadbeef");
        TwinPredictionCache.TryGet(other, out _).Should().BeFalse();
    }

    [Fact]
    public void Put_Overwrites_Same_Key()
    {
        var w = Wts(); var i = Inp(7L);
        var k = Key(7L, w, i);
        var p1 = TwinPredictor.Predict(w, i, D, E, N);
        TwinPredictionCache.Put(k, p1);
        TwinPredictionCache.Put(k, p1);
        TwinPredictionCache.Count.Should().Be(1);
    }

    [Fact]
    public void Clear_Empties()
    {
        var w = Wts(); var i = Inp(7L);
        TwinPredictionCache.Put(Key(7L, w, i), TwinPredictor.Predict(w, i, D, E, N));
        TwinPredictionCache.Clear();
        TwinPredictionCache.Count.Should().Be(0);
    }

    [Fact]
    public void Cache_Key_Equality_By_Value()
    {
        var a = new TwinCacheKey(1L, "h1", "h2");
        var b = new TwinCacheKey(1L, "h1", "h2");
        a.Should().Be(b);
        a.GetHashCode().Should().Be(b.GetHashCode());
    }
}
