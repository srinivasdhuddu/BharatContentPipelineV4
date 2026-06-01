// E15.T2 — Reflective score input v1 (KAN-269).

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Taste.V1.Input;
using Xunit;

namespace IntegrationTests.Taste;

[Trait("Phase", "Real-Taste-T2")]
public sealed class TasteScoreInputTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static ImmutableArray<AxisScore> Scores() =>
        ImmutableArray.Create(
            new AxisScore("rasa.shanta", 800_000L),
            new AxisScore("rasa.veera", 600_000L),
            new AxisScore("rasa.karuna", 400_000L));

    private static TasteScoreInput Signed() =>
        TasteScoreInputSigner.Sign(
            TasteScoreInputSigner.Assemble("rcpt-1", Scores()),
            D, E, N);

    [Fact]
    public void Signed_Verifies()
    {
        var i = Signed();
        TasteScoreInputSigner.Verify(i, E, N).Should().BeTrue();
        i.Schema.Should().Be(TasteScoreInput.SchemaTag);
    }

    [Fact]
    public void Refuses_Receipt_Id_Empty()
    {
        Action a = () => TasteScoreInputSigner.Assemble("", Scores());
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.taste.input|receipt-id-empty");
    }

    [Fact]
    public void Refuses_Scores_Default()
    {
        Action a = () => TasteScoreInputSigner.Assemble("r", default);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.taste.input|axis-scores-default");
    }

    [Fact]
    public void Refuses_Scores_Empty()
    {
        Action a = () => TasteScoreInputSigner.Assemble("r", ImmutableArray<AxisScore>.Empty);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.taste.input|axis-scores-empty");
    }

    [Fact]
    public void Refuses_Axis_Tag_Empty()
    {
        Action a = () => TasteScoreInputSigner.Assemble("r", ImmutableArray.Create(new AxisScore("", 0)));
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.taste.input|axis-tag-empty");
    }

    [Fact]
    public void Refuses_Score_Out_Of_Range_High()
    {
        Action a = () => TasteScoreInputSigner.Assemble("r", ImmutableArray.Create(new AxisScore("a", 1_000_001L)));
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.taste.input|score-out-of-range");
    }

    [Fact]
    public void Refuses_Score_Out_Of_Range_Low()
    {
        Action a = () => TasteScoreInputSigner.Assemble("r", ImmutableArray.Create(new AxisScore("a", -1L)));
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.taste.input|score-out-of-range");
    }

    [Fact]
    public void Refuses_Duplicate_Axis()
    {
        var bad = ImmutableArray.Create(new AxisScore("a", 1), new AxisScore("a", 2));
        Action a = () => TasteScoreInputSigner.Assemble("r", bad);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.taste.input|duplicate-axis");
    }

    [Fact]
    public void Different_Scores_Different_Hash()
    {
        var a = Signed();
        var b = TasteScoreInputSigner.Sign(
            TasteScoreInputSigner.Assemble("rcpt-1",
                ImmutableArray.Create(
                    new AxisScore("rasa.shanta", 800_001L),
                    new AxisScore("rasa.veera", 600_000L),
                    new AxisScore("rasa.karuna", 400_000L))),
            D, E, N);
        a.InputHashBlake2b.Should().NotBe(b.InputHashBlake2b);
    }

    [Fact]
    public void Tamper_Score_Breaks_Verify()
    {
        var i = Signed();
        var t = i with { AxisScores = i.AxisScores.SetItem(0, i.AxisScores[0] with { ScoreMicro = 1 }) };
        TasteScoreInputSigner.Verify(t, E, N).Should().BeFalse();
    }

    [Fact]
    public void Unsigned_Verify_False()
    {
        var i = Signed();
        TasteScoreInputSigner.Verify(i with { SignatureHex = "" }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Score_Boundary_Zero_And_Max_Allowed()
    {
        var ok = TasteScoreInputSigner.Sign(
            TasteScoreInputSigner.Assemble("r",
                ImmutableArray.Create(new AxisScore("a", 0), new AxisScore("b", 1_000_000L))),
            D, E, N);
        TasteScoreInputSigner.Verify(ok, E, N).Should().BeTrue();
    }
}
