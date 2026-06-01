// E9.T1 — Twin weights primitive.

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.TwinReal.V1.Weights;
using Xunit;

namespace IntegrationTests.TwinReal;

[Trait("Phase", "Real-Twin-T1")]
public sealed class TwinWeightsTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TwinWeights Signed() =>
        TwinWeightsSigner.Sign(
            TwinWeightsSigner.Assemble("w-v1", 1_000_000L, ImmutableArray.Create(100L, 200L, 300L)),
            D, E, N);

    [Fact]
    public void Signed_Verifies()
    {
        var w = Signed();
        TwinWeightsSigner.Verify(w, E, N).Should().BeTrue();
        w.Schema.Should().Be(TwinWeights.SchemaTag);
    }

    [Fact]
    public void Refuses_Id_Empty()
    {
        Action a = () => TwinWeightsSigner.Assemble("", 1L, ImmutableArray.Create(1L));
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.twin.real.weights|weights-id-empty");
    }

    [Fact]
    public void Refuses_Version_Non_Positive()
    {
        Action a = () => TwinWeightsSigner.Assemble("w", 0L, ImmutableArray.Create(1L));
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.twin.real.weights|version-non-positive");
    }

    [Fact]
    public void Refuses_Weights_Default()
    {
        Action a = () => TwinWeightsSigner.Assemble("w", 1L, default);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.twin.real.weights|weights-default");
    }

    [Fact]
    public void Refuses_Weights_Empty()
    {
        Action a = () => TwinWeightsSigner.Assemble("w", 1L, ImmutableArray<long>.Empty);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.twin.real.weights|weights-empty");
    }

    [Fact]
    public void Different_Weights_Different_Hash()
    {
        var a = Signed();
        var b = TwinWeightsSigner.Sign(
            TwinWeightsSigner.Assemble("w-v1", 1_000_000L, ImmutableArray.Create(101L, 200L, 300L)), D, E, N);
        a.WeightsHashBlake2b.Should().NotBe(b.WeightsHashBlake2b);
    }

    [Fact]
    public void Tamper_Breaks_Verify()
    {
        var w = Signed();
        TwinWeightsSigner.Verify(w with { Weights = w.Weights.SetItem(0, 999L) }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Unsigned_Verify_False()
    {
        var w = Signed();
        TwinWeightsSigner.Verify(w with { SignatureHex = "" }, E, N).Should().BeFalse();
    }
}
