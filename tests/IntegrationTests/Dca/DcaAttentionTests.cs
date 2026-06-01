// E37 — Dynamic Cinematic Attention (DCA).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Dca.V1;
using SharedLibrary.Intelligence.Ens.V1;
using Xunit;

namespace IntegrationTests.Dca;

[Trait("Phase", "Real-Dca-E37")]
public sealed class DcaAttentionTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static EnsEmotionalTensor Manual(string beat,
        double tension, double divinity, double grief, double intimacy,
        double awe, double fear, double hope, double war) =>
        EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble(beat, tension, divinity, grief, intimacy, awe, fear, hope, war),
            D, E, N);

    [Fact]
    public void Signed_Verifies()
    {
        var a = Manual("b1", 0.1, 0.1, 0.1, 0.1, 0.1, 0.1, 0.5, 0.1);
        var b = Manual("b2", 0.3, 0.1, 0.1, 0.1, 0.1, 0.2, 0.4, 0.2);
        var r = DcaAttentionSigner.Sign(DcaAttentionSigner.Assemble(a, b), D, E, N);
        DcaAttentionSigner.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(DcaAttentionReceipt.SchemaTag);
    }

    [Fact]
    public void Determinism()
    {
        var a = Manual("b1", 0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.5, 0.2);
        var b = Manual("b2", 0.6, 0.1, 0.2, 0.1, 0.1, 0.5, 0.2, 0.6);
        var r1 = DcaAttentionSigner.Sign(DcaAttentionSigner.Assemble(a, b), D, E, N);
        var r2 = DcaAttentionSigner.Sign(DcaAttentionSigner.Assemble(a, b), D, E, N);
        r1.AttentionHashBlake2b.Should().Be(r2.AttentionHashBlake2b);
    }

    [Fact]
    public void Rising_Intensity_Yields_Push()
    {
        var a = Manual("b1", 0.1, 0.5, 0.1, 0.5, 0.1, 0.1, 0.8, 0.1);
        var b = Manual("b2", 0.4, 0.2, 0.3, 0.2, 0.1, 0.4, 0.2, 0.4);
        var r = DcaAttentionSigner.Assemble(a, b);
        r.ActionKind.Should().Be(CameraActionKind.Push);
        r.IntensityDelta.Should().BeGreaterThan(DcaAttentionReceipt.PushPullIntensityThreshold);
    }

    [Fact]
    public void Cooling_Intensity_Yields_Pull()
    {
        var a = Manual("b1", 0.6, 0.1, 0.5, 0.2, 0.1, 0.6, 0.1, 0.6);
        var b = Manual("b2", 0.1, 0.7, 0.1, 0.5, 0.1, 0.1, 0.8, 0.1);
        var r = DcaAttentionSigner.Assemble(a, b);
        r.ActionKind.Should().Be(CameraActionKind.Pull);
        r.IntensityDelta.Should().BeLessThan(-DcaAttentionReceipt.PushPullIntensityThreshold);
    }

    [Fact]
    public void Tiny_Change_Yields_Dwell()
    {
        var a = Manual("b1", 0.3, 0.3, 0.3, 0.3, 0.3, 0.3, 0.3, 0.3);
        var b = Manual("b2", 0.305, 0.3, 0.3, 0.3, 0.3, 0.3, 0.3, 0.3);
        var r = DcaAttentionSigner.Assemble(a, b);
        r.ActionKind.Should().Be(CameraActionKind.Dwell);
        r.CurvatureMagnitude.Should().BeLessThan(DcaAttentionReceipt.DwellMagnitudeBelow);
    }

    [Fact]
    public void Massive_Change_Yields_Cut()
    {
        var a = Manual("b1", 0.0, 1.0, 0.0, 1.0, 0.0, 0.0, 1.0, 0.0);
        var b = Manual("b2", 1.0, 0.0, 1.0, 0.0, 1.0, 1.0, 0.0, 1.0);
        var r = DcaAttentionSigner.Assemble(a, b);
        r.ActionKind.Should().Be(CameraActionKind.Cut);
        r.CurvatureMagnitude.Should().BeGreaterThanOrEqualTo(DcaAttentionReceipt.CutMagnitudeAtOrAbove);
    }

    [Fact]
    public void Carries_Both_Source_Hashes()
    {
        var a = Manual("b1", 0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.5, 0.2);
        var b = Manual("b2", 0.4, 0.2, 0.2, 0.2, 0.2, 0.4, 0.3, 0.4);
        var r = DcaAttentionSigner.Assemble(a, b);
        r.SourceTensorFromHashBlake2b.Should().Be(a.TensorHashBlake2b);
        r.SourceTensorToHashBlake2b.Should().Be(b.TensorHashBlake2b);
    }

    [Fact]
    public void Refuses_Same_Beat()
    {
        var a = Manual("b1", 0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.5, 0.2);
        Action act = () => DcaAttentionSigner.Assemble(a, a);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.dca.attention|from-to-same-beat");
    }

    [Fact]
    public void Refuses_Unsigned_From()
    {
        var a = EnsEmotionalTensorSigner.Sample("b1", 1);
        var b = Manual("b2", 0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.5, 0.2);
        Action act = () => DcaAttentionSigner.Assemble(a, b);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.dca.attention|from-tensor-unsigned");
    }

    [Fact]
    public void Refuses_Unsigned_To()
    {
        var a = Manual("b1", 0.2, 0.2, 0.2, 0.2, 0.2, 0.2, 0.5, 0.2);
        var b = EnsEmotionalTensorSigner.Sample("b2", 1);
        Action act = () => DcaAttentionSigner.Assemble(a, b);
        act.Should().Throw<InvalidOperationException>().WithMessage("cinema.dca.attention|to-tensor-unsigned");
    }

    [Fact]
    public void Tamper_ActionKind_Breaks_Verify()
    {
        var a = Manual("b1", 0.1, 0.5, 0.1, 0.5, 0.1, 0.1, 0.8, 0.1);
        var b = Manual("b2", 0.4, 0.2, 0.3, 0.2, 0.1, 0.4, 0.2, 0.4);
        var r = DcaAttentionSigner.Sign(DcaAttentionSigner.Assemble(a, b), D, E, N);
        DcaAttentionSigner.Verify(r with { ActionKind = CameraActionKind.Cut }, E, N).Should().BeFalse();
    }
}
