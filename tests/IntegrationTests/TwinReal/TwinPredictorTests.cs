// E9.T3 — Twin predictor.

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.TwinReal.V1.Input;
using SharedLibrary.Intelligence.TwinReal.V1.Predictor;
using SharedLibrary.Intelligence.TwinReal.V1.Weights;
using Xunit;

namespace IntegrationTests.TwinReal;

[Trait("Phase", "Real-Twin-T3")]
public sealed class TwinPredictorTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TwinWeights Wts(params long[] w) =>
        TwinWeightsSigner.Sign(TwinWeightsSigner.Assemble("w1", 1_000_000L, ImmutableArray.Create(w)), D, E, N);

    private static TwinInput Inp(params long[] f) =>
        TwinInputSigner.Sign(TwinInputSigner.Assemble("i1", 42L, ImmutableArray.Create(f)), D, E, N);

    [Fact]
    public void Predict_Computes_Score()
    {
        // sum = 1*1_000_000 + 2*2_000_000 + 3*3_000_000 = 14_000_000 ; /1_000_000 = 14
        var p = TwinPredictor.Predict(Wts(1L, 2L, 3L), Inp(1_000_000L, 2_000_000L, 3_000_000L), D, E, N);
        p.ScoreMicro.Should().Be(14L);
        p.Schema.Should().Be(TwinPrediction.SchemaTag);
    }

    [Fact]
    public void Predict_Signed_Verifies()
    {
        var p = TwinPredictor.Predict(Wts(1L), Inp(2L), D, E, N);
        TwinPredictor.Verify(p, E, N).Should().BeTrue();
    }

    [Fact]
    public void Determinism_Repeated_Identical_Hash()
    {
        var a = TwinPredictor.Predict(Wts(1L, 2L), Inp(5L, 7L), D, E, N);
        var b = TwinPredictor.Predict(Wts(1L, 2L), Inp(5L, 7L), D, E, N);
        a.PredictionHashBlake2b.Should().Be(b.PredictionHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Refuses_Weights_Unsigned()
    {
        var bad = TwinWeightsSigner.Assemble("w", 1L, ImmutableArray.Create(1L));
        Action a = () => TwinPredictor.Predict(bad, Inp(1L), D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.twin.real.predictor|weights-unsigned");
    }

    [Fact]
    public void Refuses_Input_Unsigned()
    {
        var bad = TwinInputSigner.Assemble("i", 1L, ImmutableArray.Create(1L));
        Action a = () => TwinPredictor.Predict(Wts(1L), bad, D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.twin.real.predictor|input-unsigned");
    }

    [Fact]
    public void Refuses_Length_Mismatch()
    {
        Action a = () => TwinPredictor.Predict(Wts(1L, 2L), Inp(3L), D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.twin.real.predictor|length-mismatch");
    }

    [Fact]
    public void Tamper_Score_Breaks_Verify()
    {
        var p = TwinPredictor.Predict(Wts(1L), Inp(2L), D, E, N);
        TwinPredictor.Verify(p with { ScoreMicro = p.ScoreMicro + 1 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Carries_Source_Hashes()
    {
        var w = Wts(1L);
        var i = Inp(1L);
        var p = TwinPredictor.Predict(w, i, D, E, N);
        p.WeightsHashBlake2b.Should().Be(w.WeightsHashBlake2b);
        p.InputHashBlake2b.Should().Be(i.InputHashBlake2b);
    }
}
