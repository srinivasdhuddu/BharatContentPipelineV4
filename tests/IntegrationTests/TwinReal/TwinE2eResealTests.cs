// E9.T6 — Twin end-to-end reseal: weights -> input -> CIL#2 cache -> predictor -> CIL#1+#3 proposal.

using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.TwinReal.V1.Cache;
using SharedLibrary.Intelligence.TwinReal.V1.Input;
using SharedLibrary.Intelligence.TwinReal.V1.Predictor;
using SharedLibrary.Intelligence.TwinReal.V1.Proposal;
using SharedLibrary.Intelligence.TwinReal.V1.Weights;
using Xunit;

namespace IntegrationTests.TwinReal;

[Collection("TwinCache")]
[Trait("Phase", "Real-Twin-T6")]
public sealed class TwinE2eResealTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    public TwinE2eResealTests() => TwinPredictionCache.Clear();

    public static TheoryData<string, long[], long[], long, int, int> Fixtures => new()
    {
        // label, weights, features, seed, expectedTop, expectedBot
        { "low",  new[] { 1L, 1L }, new[] { 1L, 2L }, 11L, 1, 0 },
        { "mid",  new[] { 2L, 3L }, new[] { 4L, 5L }, 22L, 1, 0 },
        { "high", new[] { 9L, 4L }, new[] { 7L, 1L }, 33L, 0, 1 },
    };

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void Reseal_End_To_End(string label, long[] ws, long[] fs, long seed, int topIdx, int botIdx)
    {
        _ = label;
        var w = TwinWeightsSigner.Sign(TwinWeightsSigner.Assemble("w", 1L, ImmutableArray.Create(ws)), D, E, N);
        var i = TwinInputSigner.Sign(TwinInputSigner.Assemble("i", seed, ImmutableArray.Create(fs)), D, E, N);
        TwinWeightsSigner.Verify(w, E, N).Should().BeTrue();
        TwinInputSigner.Verify(i, E, N).Should().BeTrue();

        var key = new TwinCacheKey(seed, w.WeightsHashBlake2b, i.InputHashBlake2b);
        TwinPredictionCache.TryGet(key, out _).Should().BeFalse();
        var p1 = TwinPredictor.Predict(w, i, D, E, N);
        TwinPredictionCache.Put(key, p1);

        TwinPredictionCache.TryGet(key, out var hit).Should().BeTrue();
        hit.Should().Be(p1);

        var prop = TwinProposalAssembler.Assemble(hit, w, i, D, E, N);
        TwinProposalAssembler.Verify(prop, E, N).Should().BeTrue();
        prop.NeverGatesDeterminism.Should().BeTrue();
        var topContrib = ws[topIdx] * fs[topIdx];
        var botContrib = ws[botIdx] * fs[botIdx];
        prop.Counterfactual.Should().Be(
            $"cinema.twin.real.proposal|score:{p1.ScoreMicro}|axis-top:{topIdx}/{topContrib}|axis-bot:{botIdx}/{botContrib}");
    }

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void Determinism_Identical_Across_Reruns(string label, long[] ws, long[] fs, long seed, int topIdx, int botIdx)
    {
        _ = (label, topIdx, botIdx);
        var w = TwinWeightsSigner.Sign(TwinWeightsSigner.Assemble("w", 1L, ImmutableArray.Create(ws)), D, E, N);
        var i = TwinInputSigner.Sign(TwinInputSigner.Assemble("i", seed, ImmutableArray.Create(fs)), D, E, N);
        var pA = TwinPredictor.Predict(w, i, D, E, N);
        var pB = TwinPredictor.Predict(w, i, D, E, N);
        pA.PredictionHashBlake2b.Should().Be(pB.PredictionHashBlake2b);
        var propA = TwinProposalAssembler.Assemble(pA, w, i, D, E, N);
        var propB = TwinProposalAssembler.Assemble(pB, w, i, D, E, N);
        propA.ProposalHashBlake2b.Should().Be(propB.ProposalHashBlake2b);
        propA.SignatureHex.Should().Be(propB.SignatureHex);
    }
}
