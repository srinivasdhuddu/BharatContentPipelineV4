// E9.T2 — Twin input primitive.

using System;
using System.Collections.Immutable;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.TwinReal.V1.Input;
using Xunit;

namespace IntegrationTests.TwinReal;

[Trait("Phase", "Real-Twin-T2")]
public sealed class TwinInputTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static TwinInput Signed() =>
        TwinInputSigner.Sign(
            TwinInputSigner.Assemble("i1", 42L, ImmutableArray.Create(1L, 2L, 3L)),
            D, E, N);

    [Fact]
    public void Signed_Verifies()
    {
        var i = Signed();
        TwinInputSigner.Verify(i, E, N).Should().BeTrue();
        i.Schema.Should().Be(TwinInput.SchemaTag);
    }

    [Fact]
    public void Refuses_Id_Empty()
    {
        Action a = () => TwinInputSigner.Assemble("", 1L, ImmutableArray.Create(1L));
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.twin.real.input|input-id-empty");
    }

    [Fact]
    public void Refuses_Seed_Non_Positive()
    {
        Action a = () => TwinInputSigner.Assemble("i", 0L, ImmutableArray.Create(1L));
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.twin.real.input|seed-non-positive");
    }

    [Fact]
    public void Refuses_Features_Default()
    {
        Action a = () => TwinInputSigner.Assemble("i", 1L, default);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.twin.real.input|features-default");
    }

    [Fact]
    public void Refuses_Features_Empty()
    {
        Action a = () => TwinInputSigner.Assemble("i", 1L, ImmutableArray<long>.Empty);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.twin.real.input|features-empty");
    }

    [Fact]
    public void Different_Features_Different_Hash()
    {
        var a = Signed();
        var b = TwinInputSigner.Sign(
            TwinInputSigner.Assemble("i1", 42L, ImmutableArray.Create(1L, 2L, 4L)), D, E, N);
        a.InputHashBlake2b.Should().NotBe(b.InputHashBlake2b);
    }

    [Fact]
    public void Tamper_Breaks_Verify()
    {
        var i = Signed();
        TwinInputSigner.Verify(i with { Features = i.Features.SetItem(0, 999L) }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Unsigned_Verify_False()
    {
        var i = Signed();
        TwinInputSigner.Verify(i with { SignatureHex = "" }, E, N).Should().BeFalse();
    }
}
