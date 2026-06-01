// E9.T5 — Twin CIL#1+#3 proposal.

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.TwinReal.V1.Input;
using SharedLibrary.Intelligence.TwinReal.V1.Predictor;
using SharedLibrary.Intelligence.TwinReal.V1.Proposal;
using SharedLibrary.Intelligence.TwinReal.V1.Weights;
using Xunit;

namespace IntegrationTests.TwinReal;

[Trait("Phase", "Real-Twin-T5")]
public sealed class TwinProposalAssemblerTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TwinWeights Wts(params long[] w) =>
        TwinWeightsSigner.Sign(TwinWeightsSigner.Assemble("w", 1L, ImmutableArray.Create(w)), D, E, N);

    private static TwinInput Inp(params long[] f) =>
        TwinInputSigner.Sign(TwinInputSigner.Assemble("i", 9L, ImmutableArray.Create(f)), D, E, N);

    private static (TwinWeights w, TwinInput i, TwinPrediction p) Triple(long[] w, long[] f)
    {
        var ww = Wts(w);
        var ii = Inp(f);
        return (ww, ii, TwinPredictor.Predict(ww, ii, D, E, N));
    }

    [Fact]
    public void Assemble_Signed_Verifies()
    {
        var (w, i, p) = Triple(new[] { 1L, 2L }, new[] { 3L, 4L });
        var prop = TwinProposalAssembler.Assemble(p, w, i, D, E, N);
        TwinProposalAssembler.Verify(prop, E, N).Should().BeTrue();
        prop.Schema.Should().Be(TwinProposal.SchemaTag);
        prop.NeverGatesDeterminism.Should().BeTrue();
    }

    [Fact]
    public void Counterfactual_Picks_Top_And_Bot()
    {
        // contribs: 1*3=3 (idx 0, bot), 2*4=8 (idx 1, top)
        var (w, i, p) = Triple(new[] { 1L, 2L }, new[] { 3L, 4L });
        var prop = TwinProposalAssembler.Assemble(p, w, i, D, E, N);
        prop.Counterfactual.Should().Be(
            $"cinema.twin.real.proposal|score:{p.ScoreMicro}|axis-top:1/8|axis-bot:0/3");
    }

    [Fact]
    public void Refuses_Prediction_Unsigned()
    {
        var (w, i, _) = Triple(new[] { 1L }, new[] { 1L });
        var unsigned = new TwinPrediction(TwinPrediction.SchemaTag, w.WeightsHashBlake2b, i.InputHashBlake2b, 0L, "", "");
        Action a = () => TwinProposalAssembler.Assemble(unsigned, w, i, D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.twin.real.proposal|prediction-unsigned");
    }

    [Fact]
    public void Refuses_Length_Mismatch()
    {
        var (w, i, p) = Triple(new[] { 1L, 2L }, new[] { 3L, 4L });
        var iShort = TwinInputSigner.Sign(TwinInputSigner.Assemble("i", 9L, ImmutableArray.Create(3L)), D, E, N);
        Action a = () => TwinProposalAssembler.Assemble(p, w, iShort, D, E, N);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.twin.real.proposal|weights-input-length-mismatch");
    }

    [Fact]
    public void NeverGates_Forced_True()
    {
        var (w, i, p) = Triple(new[] { 1L }, new[] { 1L });
        var prop = TwinProposalAssembler.Assemble(p, w, i, D, E, N);
        var lying = prop with { NeverGatesDeterminism = false };
        TwinProposalAssembler.Verify(lying, E, N).Should().BeFalse();
    }

    [Fact]
    public void Carries_Prediction_Hash_And_Score()
    {
        var (w, i, p) = Triple(new[] { 5L, 7L }, new[] { 11L, 13L });
        var prop = TwinProposalAssembler.Assemble(p, w, i, D, E, N);
        prop.PredictionHashBlake2b.Should().Be(p.PredictionHashBlake2b);
        prop.ScoreMicro.Should().Be(p.ScoreMicro);
    }

    [Fact]
    public void Tamper_Score_Breaks_Verify()
    {
        var (w, i, p) = Triple(new[] { 1L }, new[] { 1L });
        var prop = TwinProposalAssembler.Assemble(p, w, i, D, E, N);
        TwinProposalAssembler.Verify(prop with { ScoreMicro = prop.ScoreMicro + 1 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Determinism_Repeated_Identical_Hash()
    {
        var (w, i, p) = Triple(new[] { 2L, 3L }, new[] { 5L, 7L });
        var a = TwinProposalAssembler.Assemble(p, w, i, D, E, N);
        var b = TwinProposalAssembler.Assemble(p, w, i, D, E, N);
        a.ProposalHashBlake2b.Should().Be(b.ProposalHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }
}
