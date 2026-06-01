// E18.G1 — Shot primitive (KAN-286).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cinema.Grammar.V1.Shot;
using Xunit;

namespace IntegrationTests.Cinema.Grammar;

[Trait("Phase", "Real-Cinema-G1")]
public sealed class ShotPrimitiveTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static ShotPrimitive Make() =>
        ShotPrimitiveSigner.Sign(ShotPrimitiveSigner.Assemble("s01", "framing.medium", 35_000_000, "movement.dolly-in", 4_500_000), D, E, N);

    [Fact] public void Schema_Tag_Is_Versioned()
        => Make().Schema.Should().Be("cinema.cinema.grammar.shot.v1");

    [Fact] public void Sign_And_Verify_Roundtrip()
        => ShotPrimitiveSigner.Verify(Make(), E, N).Should().BeTrue();

    [Fact] public void Tamper_Lens_Breaks_Verify()
    {
        var s = Make();
        ShotPrimitiveSigner.Verify(s with { LensMmMicro = s.LensMmMicro + 1 }, E, N).Should().BeFalse();
    }

    [Fact] public void Tamper_Framing_Breaks_Verify()
    {
        var s = Make();
        ShotPrimitiveSigner.Verify(s with { FramingTag = "framing.wide" }, E, N).Should().BeFalse();
    }

    [Fact] public void Refuses_ShotId_Empty()
    {
        Action a = () => ShotPrimitiveSigner.Assemble(" ", "f", 1, "m", 1);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cinema.grammar.shot|shot-id-empty");
    }

    [Fact] public void Refuses_Framing_Empty()
    {
        Action a = () => ShotPrimitiveSigner.Assemble("s", "", 1, "m", 1);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cinema.grammar.shot|framing-tag-empty");
    }

    [Fact] public void Refuses_Lens_Non_Positive()
    {
        Action a = () => ShotPrimitiveSigner.Assemble("s", "f", 0, "m", 1);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cinema.grammar.shot|lens-mm-non-positive");
    }

    [Fact] public void Refuses_Movement_Empty()
    {
        Action a = () => ShotPrimitiveSigner.Assemble("s", "f", 1, "", 1);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cinema.grammar.shot|movement-tag-empty");
    }

    [Fact] public void Refuses_Duration_Non_Positive()
    {
        Action a = () => ShotPrimitiveSigner.Assemble("s", "f", 1, "m", 0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cinema.grammar.shot|duration-non-positive");
    }
}
