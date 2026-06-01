// E34 — Emotional Nervous System tensor (Jira KAN-328 spec).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ens.V1;
using Xunit;

namespace IntegrationTests.Ens;

[Trait("Phase", "Real-Ens-E34-Tensor")]
public sealed class EnsEmotionalTensorTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    [Fact]
    public void Sample_Then_Sign_Verifies()
    {
        var t = EnsEmotionalTensorSigner.Sample("b1", 42);
        var signed = EnsEmotionalTensorSigner.Sign(t, D, E, N);
        EnsEmotionalTensorSigner.Verify(signed, E, N).Should().BeTrue();
    }

    [Fact]
    public void Sample_Is_Deterministic()
    {
        var a = EnsEmotionalTensorSigner.Sample("b1", 42);
        var b = EnsEmotionalTensorSigner.Sample("b1", 42);
        a.Tension.Should().Be(b.Tension);
        a.Awe.Should().Be(b.Awe);
        a.WarPressure.Should().Be(b.WarPressure);
    }

    [Fact]
    public void Sample_Different_Seed_Different_Values()
    {
        var a = EnsEmotionalTensorSigner.Sample("b1", 42);
        var b = EnsEmotionalTensorSigner.Sample("b1", 43);
        a.Tension.Should().NotBe(b.Tension);
    }

    [Fact]
    public void Sampled_Axes_Within_Unit_Interval()
    {
        var t = EnsEmotionalTensorSigner.Sample("b1", 7);
        new[] { t.Tension, t.Divinity, t.Grief, t.Intimacy, t.Awe, t.Fear, t.Hope, t.WarPressure }
            .Should().OnlyContain(v => v >= 0.0 && v <= 1.0);
    }

    [Fact]
    public void Refuses_Empty_BeatId()
    {
        Action a = () => EnsEmotionalTensorSigner.Assemble("", 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ens.tensor|beat-id-empty");
    }

    [Theory]
    [InlineData(-0.1, 0.5, "tension-out-of-range")]
    [InlineData(1.1, 0.5, "tension-out-of-range")]
    [InlineData(0.5, -0.1, "divinity-out-of-range")]
    public void Refuses_OutOfRange(double tension, double divinity, string expected)
    {
        Action a = () => EnsEmotionalTensorSigner.Assemble("b1", tension, divinity, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);
        a.Should().Throw<InvalidOperationException>().WithMessage($"cinema.ens.tensor|{expected}");
    }

    [Fact]
    public void Refuses_NaN()
    {
        Action a = () => EnsEmotionalTensorSigner.Assemble("b1", double.NaN, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5, 0.5);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ens.tensor|tension-not-finite");
    }

    [Fact]
    public void Tamper_Tension_Breaks_Verify()
    {
        var t = EnsEmotionalTensorSigner.Sign(EnsEmotionalTensorSigner.Sample("b1", 42), D, E, N);
        EnsEmotionalTensorSigner.Verify(t with { Tension = 0.0 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Different_BeatId_Different_Tensor()
    {
        var a = EnsEmotionalTensorSigner.Sample("b1", 42);
        var b = EnsEmotionalTensorSigner.Sample("b2", 42);
        a.Tension.Should().NotBe(b.Tension);
    }
}
