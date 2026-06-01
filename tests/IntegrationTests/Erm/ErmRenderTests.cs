// E41 — Emotional Render Modes (ERM).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Erm.V1;
using Xunit;

namespace IntegrationTests.Erm;

[Trait("Phase", "Real-Erm-E41")]
public sealed class ErmRenderTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static EnsEmotionalTensor Tensor(string beat = "b1", long seed = 42) =>
        EnsEmotionalTensorSigner.Sign(EnsEmotionalTensorSigner.Sample(beat, seed), D, E, N);

    private static ErmRenderReceipt Signed(string story = "founders-arc", string nativity = "bharat-classical") =>
        ErmRenderSigner.Sign(ErmRenderSigner.Assemble(Tensor(), story, nativity), D, E, N);

    [Fact]
    public void Signed_Verifies()
    {
        var r = Signed();
        ErmRenderSigner.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(ErmRenderReceipt.SchemaTag);
    }

    [Fact]
    public void All_Axes_Within_Unit_Interval()
    {
        var r = Signed();
        new[] { r.LightingDiffusion, r.ShadowStability, r.ColorBreathing, r.DepthFalloff }
            .Should().OnlyContain(v => v >= 0.0 && v <= 1.0);
    }

    [Fact]
    public void Determinism_Enables_Rerender()
    {
        var a = Signed();
        var b = Signed();
        a.RenderHashBlake2b.Should().Be(b.RenderHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Different_Story_Different_Render()
    {
        var a = Signed(story: "founders-arc");
        var b = Signed(story: "war-arc");
        a.RenderHashBlake2b.Should().NotBe(b.RenderHashBlake2b);
    }

    [Fact]
    public void Different_Nativity_Different_Render()
    {
        var a = Signed(nativity: "bharat-classical");
        var b = Signed(nativity: "bharat-folk");
        a.RenderHashBlake2b.Should().NotBe(b.RenderHashBlake2b);
    }

    [Fact]
    public void Carries_Source_Tensor_Hash()
    {
        var t = Tensor();
        var r = ErmRenderSigner.Sign(ErmRenderSigner.Assemble(t, "s", "n"), D, E, N);
        r.SourceTensorHashBlake2b.Should().Be(t.TensorHashBlake2b);
    }

    [Fact]
    public void Refuses_Empty_Story()
    {
        Action a = () => ErmRenderSigner.Assemble(Tensor(), "", "n");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.erm.render|story-axis-empty");
    }

    [Fact]
    public void Refuses_Empty_Nativity()
    {
        Action a = () => ErmRenderSigner.Assemble(Tensor(), "s", "");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.erm.render|nativity-axis-empty");
    }

    [Fact]
    public void Refuses_Unsigned_Source_Tensor()
    {
        var draft = EnsEmotionalTensorSigner.Sample("b1", 42);
        Action a = () => ErmRenderSigner.Assemble(draft, "s", "n");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.erm.render|source-tensor-unsigned");
    }

    [Fact]
    public void Tamper_Diffusion_Breaks_Verify()
    {
        var r = Signed();
        ErmRenderSigner.Verify(r with { LightingDiffusion = 0.0 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Calm_Yields_Stable_Shadows()
    {
        var t = EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble("b-calm", tension: 0.0, divinity: 1.0, grief: 0.0,
                intimacy: 1.0, awe: 1.0, fear: 0.0, hope: 1.0, warPressure: 0.0),
            D, E, N);
        var r = ErmRenderSigner.Assemble(t, "s", "n");
        r.ShadowStability.Should().Be(1.0);
    }

    [Fact]
    public void Grief_Fear_Yields_Deep_Depth_Falloff()
    {
        var t = EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble("b-dark", tension: 1.0, divinity: 0.0, grief: 1.0,
                intimacy: 0.0, awe: 0.0, fear: 1.0, hope: 0.0, warPressure: 1.0),
            D, E, N);
        var r = ErmRenderSigner.Assemble(t, "s", "n");
        r.DepthFalloff.Should().Be(1.0);
    }
}
