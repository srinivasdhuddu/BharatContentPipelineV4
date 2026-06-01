// E46 — Emotional Time System (ETS).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Ets.V1;
using Xunit;

namespace IntegrationTests.Ets;

[Trait("Phase", "Real-Ets-E46")]
public sealed class EtsTimeTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static EnsEmotionalTensor Tensor(string beat = "b1", long seed = 42) =>
        EnsEmotionalTensorSigner.Sign(EnsEmotionalTensorSigner.Sample(beat, seed), D, E, N);

    [Fact]
    public void Signed_Verifies()
    {
        var r = EtsTimeSigner.Sign(EtsTimeSigner.Assemble(Tensor(), "s", "n", 4.0), D, E, N);
        EtsTimeSigner.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(EtsTimeReceipt.SchemaTag);
    }

    [Fact]
    public void Determinism()
    {
        var a = EtsTimeSigner.Sign(EtsTimeSigner.Assemble(Tensor(), "s", "n", 4.0), D, E, N);
        var b = EtsTimeSigner.Sign(EtsTimeSigner.Assemble(Tensor(), "s", "n", 4.0), D, E, N);
        a.TimeHashBlake2b.Should().Be(b.TimeHashBlake2b);
    }

    [Fact]
    public void Stretch_Score_In_Range()
    {
        var r = EtsTimeSigner.Assemble(Tensor(), "s", "n", 4.0);
        r.StretchScore.Should().BeInRange(-1.0, 1.0);
    }

    [Fact]
    public void Hope_Yields_Compressed_Time()
    {
        var t = EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble("b-hope", tension: 0.0, divinity: 1.0, grief: 0.0,
                intimacy: 0.0, awe: 0.0, fear: 0.0, hope: 1.0, warPressure: 0.0),
            D, E, N);
        var r = EtsTimeSigner.Assemble(t, "s", "n", 4.0);
        r.StretchScore.Should().BeLessThan(0.0);
        r.DilationMultiplier.Should().BeLessThan(1.0);
        r.DilatedDurationSeconds.Should().BeLessThan(r.BaseDurationSeconds);
    }

    [Fact]
    public void Grief_Fear_Yields_Dilated_Time()
    {
        var t = EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble("b-grief", tension: 1.0, divinity: 0.0, grief: 1.0,
                intimacy: 0.0, awe: 0.0, fear: 1.0, hope: 0.0, warPressure: 0.0),
            D, E, N);
        var r = EtsTimeSigner.Assemble(t, "s", "n", 4.0);
        r.StretchScore.Should().BeGreaterThan(0.0);
        r.DilationMultiplier.Should().BeGreaterThan(1.0);
        r.DilatedDurationSeconds.Should().BeGreaterThan(r.BaseDurationSeconds);
    }

    [Fact]
    public void Multiplier_Is_Two_To_The_Stretch()
    {
        var r = EtsTimeSigner.Assemble(Tensor(), "s", "n", 4.0);
        r.DilationMultiplier.Should().BeApproximately(Math.Pow(2.0, r.StretchScore), 1e-12);
        r.DilatedDurationSeconds.Should().BeApproximately(r.BaseDurationSeconds * r.DilationMultiplier, 1e-9);
    }

    [Fact]
    public void Refuses_Non_Positive_Duration()
    {
        Action a = () => EtsTimeSigner.Assemble(Tensor(), "s", "n", 0.0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ets.time|base-duration-non-positive");
    }

    [Fact]
    public void Refuses_Empty_Story()
    {
        Action a = () => EtsTimeSigner.Assemble(Tensor(), "", "n", 4.0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ets.time|story-axis-empty");
    }

    [Fact]
    public void Refuses_Unsigned_Source_Tensor()
    {
        var draft = EnsEmotionalTensorSigner.Sample("b1", 42);
        Action a = () => EtsTimeSigner.Assemble(draft, "s", "n", 4.0);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.ets.time|source-tensor-unsigned");
    }

    [Fact]
    public void Carries_Source_Tensor_Hash()
    {
        var t = Tensor();
        var r = EtsTimeSigner.Sign(EtsTimeSigner.Assemble(t, "s", "n", 4.0), D, E, N);
        r.SourceTensorHashBlake2b.Should().Be(t.TensorHashBlake2b);
    }

    [Fact]
    public void Tamper_Multiplier_Breaks_Verify()
    {
        var r = EtsTimeSigner.Sign(EtsTimeSigner.Assemble(Tensor(), "s", "n", 4.0), D, E, N);
        EtsTimeSigner.Verify(r with { DilationMultiplier = 99.0 }, E, N).Should().BeFalse();
    }
}
