// E38 — Emotional Sound Physics (ESP).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Esp.V1;
using Xunit;

namespace IntegrationTests.Esp;

[Trait("Phase", "Real-Esp-E38")]
public sealed class EspBgmTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static EnsEmotionalTensor Tensor(string beat = "b1", long seed = 42) =>
        EnsEmotionalTensorSigner.Sign(EnsEmotionalTensorSigner.Sample(beat, seed), D, E, N);

    private static EspBgmReceipt Signed(string story = "founders-arc", string nativity = "bharat-classical") =>
        EspBgmSigner.Sign(EspBgmSigner.Assemble(Tensor(), story, nativity), D, E, N);

    [Fact]
    public void Signed_Verifies()
    {
        var r = Signed();
        EspBgmSigner.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(EspBgmReceipt.SchemaTag);
    }

    [Fact]
    public void All_Axes_Within_Unit_Interval()
    {
        var r = Signed();
        new[] { r.AmbientBass, r.ReverbDepth, r.HarmonicInstability, r.SilenceDistribution }
            .Should().OnlyContain(v => v >= 0.0 && v <= 1.0);
    }

    [Fact]
    public void Determinism()
    {
        var a = Signed();
        var b = Signed();
        a.BgmHashBlake2b.Should().Be(b.BgmHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Different_Story_Different_Bgm()
    {
        var a = Signed(story: "founders-arc");
        var b = Signed(story: "war-arc");
        a.BgmHashBlake2b.Should().NotBe(b.BgmHashBlake2b);
    }

    [Fact]
    public void Different_Nativity_Different_Bgm()
    {
        var a = Signed(nativity: "bharat-classical");
        var b = Signed(nativity: "bharat-folk");
        a.BgmHashBlake2b.Should().NotBe(b.BgmHashBlake2b);
    }

    [Fact]
    public void Carries_Source_Tensor_Hash()
    {
        var t = Tensor();
        var r = EspBgmSigner.Sign(EspBgmSigner.Assemble(t, "s", "n"), D, E, N);
        r.SourceTensorHashBlake2b.Should().Be(t.TensorHashBlake2b);
    }

    [Fact]
    public void Refuses_Empty_Story()
    {
        Action a = () => EspBgmSigner.Assemble(Tensor(), "", "n");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.esp.bgm|story-axis-empty");
    }

    [Fact]
    public void Refuses_Empty_Nativity()
    {
        Action a = () => EspBgmSigner.Assemble(Tensor(), "s", "");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.esp.bgm|nativity-axis-empty");
    }

    [Fact]
    public void Refuses_Unsigned_Source_Tensor()
    {
        var draft = EnsEmotionalTensorSigner.Sample("b1", 42);
        Action a = () => EspBgmSigner.Assemble(draft, "s", "n");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.esp.bgm|source-tensor-unsigned");
    }

    [Fact]
    public void Tamper_Bass_Breaks_Verify()
    {
        var r = Signed();
        EspBgmSigner.Verify(r with { AmbientBass = 0.0 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void High_Grief_War_Yields_High_Bass()
    {
        var t = EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble("b-grief", tension: 1.0, divinity: 0.0, grief: 1.0,
                intimacy: 0.0, awe: 0.0, fear: 0.0, hope: 0.0, warPressure: 1.0),
            D, E, N);
        var r = EspBgmSigner.Assemble(t, "s", "n");
        r.AmbientBass.Should().Be(1.0);
    }

    [Fact]
    public void High_Divinity_Awe_Yields_High_Reverb()
    {
        var t = EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble("b-div", tension: 0.0, divinity: 1.0, grief: 0.0,
                intimacy: 0.0, awe: 1.0, fear: 0.0, hope: 0.0, warPressure: 0.0),
            D, E, N);
        var r = EspBgmSigner.Assemble(t, "s", "n");
        r.ReverbDepth.Should().Be(1.0);
    }
}
