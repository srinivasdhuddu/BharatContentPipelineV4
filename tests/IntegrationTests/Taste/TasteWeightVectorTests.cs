// E15.T1 — Taste weight vector primitive (KAN-268).

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Taste.V1.Weights;
using Xunit;

namespace IntegrationTests.Taste;

[Trait("Phase", "Real-Taste-T1")]
public sealed class TasteWeightVectorTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static ImmutableArray<TasteAxisWeight> ThreeAxes() =>
        ImmutableArray.Create(
            new TasteAxisWeight("rasa.shanta", 300_000L),
            new TasteAxisWeight("rasa.veera", 500_000L),
            new TasteAxisWeight("rasa.karuna", 200_000L));

    private static TasteWeightVector Signed() =>
        TasteWeightVectorSigner.Sign(
            TasteWeightVectorSigner.Assemble("v1.0.0", ThreeAxes()),
            D, E, N);

    [Fact]
    public void Signed_Vector_Verifies()
    {
        var v = Signed();
        TasteWeightVectorSigner.Verify(v, E, N).Should().BeTrue();
        v.Schema.Should().Be(TasteWeightVector.SchemaTag);
        v.WeightsVersion.Should().Be("v1.0.0");
        v.Weights.Length.Should().Be(3);
    }

    [Fact]
    public void Refuses_Weights_Version_Empty()
    {
        Action a = () => TasteWeightVectorSigner.Assemble("", ThreeAxes());
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.taste.weights|weights-version-empty");
    }

    [Fact]
    public void Refuses_Weights_Default()
    {
        Action a = () => TasteWeightVectorSigner.Assemble("v1", default);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.taste.weights|weights-default");
    }

    [Fact]
    public void Refuses_Weights_Empty()
    {
        Action a = () => TasteWeightVectorSigner.Assemble("v1", ImmutableArray<TasteAxisWeight>.Empty);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.taste.weights|weights-empty");
    }

    [Fact]
    public void Refuses_Axis_Tag_Empty()
    {
        var bad = ImmutableArray.Create(new TasteAxisWeight("", 1));
        Action a = () => TasteWeightVectorSigner.Assemble("v1", bad);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.taste.weights|axis-tag-empty");
    }

    [Fact]
    public void Refuses_Duplicate_Axis()
    {
        var bad = ImmutableArray.Create(
            new TasteAxisWeight("rasa.veera", 1),
            new TasteAxisWeight("rasa.veera", 2));
        Action a = () => TasteWeightVectorSigner.Assemble("v1", bad);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.taste.weights|duplicate-axis");
    }

    [Fact]
    public void Different_Version_Different_Hash()
    {
        var a = TasteWeightVectorSigner.Sign(TasteWeightVectorSigner.Assemble("v1", ThreeAxes()), D, E, N);
        var b = TasteWeightVectorSigner.Sign(TasteWeightVectorSigner.Assemble("v2", ThreeAxes()), D, E, N);
        a.WeightsHashBlake2b.Should().NotBe(b.WeightsHashBlake2b);
    }

    [Fact]
    public void Different_Weights_Different_Hash()
    {
        var other = ImmutableArray.Create(
            new TasteAxisWeight("rasa.shanta", 300_001L),
            new TasteAxisWeight("rasa.veera", 500_000L),
            new TasteAxisWeight("rasa.karuna", 200_000L));
        var a = Signed();
        var b = TasteWeightVectorSigner.Sign(TasteWeightVectorSigner.Assemble("v1.0.0", other), D, E, N);
        a.WeightsHashBlake2b.Should().NotBe(b.WeightsHashBlake2b);
    }

    [Fact]
    public void Tamper_Weight_Breaks_Verify()
    {
        var v = Signed();
        var tampered = v with { Weights = v.Weights.SetItem(0, v.Weights[0] with { WeightMicro = v.Weights[0].WeightMicro + 1 }) };
        TasteWeightVectorSigner.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Unsigned_Verify_False()
    {
        var v = Signed();
        TasteWeightVectorSigner.Verify(v with { SignatureHex = "" }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Default_Weights_Verify_Rejected()
    {
        var v = Signed();
        TasteWeightVectorSigner.Verify(v with { Weights = default }, E, N).Should().BeFalse();
    }
}
