// E45 — Runtime VFX Intelligence (RVI).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Rvi.V1;
using Xunit;

namespace IntegrationTests.Rvi;

[Trait("Phase", "Real-Rvi-E45")]
public sealed class RviVfxTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static EnsEmotionalTensor Tensor(string beat = "b1", long seed = 42) =>
        EnsEmotionalTensorSigner.Sign(EnsEmotionalTensorSigner.Sample(beat, seed), D, E, N);

    private static RviVfxReceipt Signed(string story = "founders-arc", string nativity = "bharat-classical") =>
        RviVfxSigner.Sign(RviVfxSigner.Assemble(Tensor(), story, nativity), D, E, N);

    [Fact]
    public void Signed_Verifies()
    {
        var r = Signed();
        RviVfxSigner.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(RviVfxReceipt.SchemaTag);
    }

    [Fact]
    public void All_Axes_Within_Unit_Interval()
    {
        var r = Signed();
        new[] { r.AuraIntensity, r.ParticleEmission, r.VolumetricEnergy, r.DestructionIntensity }
            .Should().OnlyContain(v => v >= 0.0 && v <= 1.0);
    }

    [Fact]
    public void Determinism()
    {
        var a = Signed();
        var b = Signed();
        a.VfxHashBlake2b.Should().Be(b.VfxHashBlake2b);
    }

    [Fact]
    public void Different_Story_Different_Vfx()
    {
        var a = Signed(story: "founders-arc");
        var b = Signed(story: "war-arc");
        a.VfxHashBlake2b.Should().NotBe(b.VfxHashBlake2b);
    }

    [Fact]
    public void Different_Nativity_Different_Vfx()
    {
        var a = Signed(nativity: "bharat-classical");
        var b = Signed(nativity: "bharat-folk");
        a.VfxHashBlake2b.Should().NotBe(b.VfxHashBlake2b);
    }

    [Fact]
    public void Carries_Source_Tensor_Hash()
    {
        var t = Tensor();
        var r = RviVfxSigner.Sign(RviVfxSigner.Assemble(t, "s", "n"), D, E, N);
        r.SourceTensorHashBlake2b.Should().Be(t.TensorHashBlake2b);
    }

    [Fact]
    public void Refuses_Empty_Story()
    {
        Action a = () => RviVfxSigner.Assemble(Tensor(), "", "n");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.rvi.vfx|story-axis-empty");
    }

    [Fact]
    public void Refuses_Empty_Nativity()
    {
        Action a = () => RviVfxSigner.Assemble(Tensor(), "s", "");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.rvi.vfx|nativity-axis-empty");
    }

    [Fact]
    public void Refuses_Unsigned_Source_Tensor()
    {
        var draft = EnsEmotionalTensorSigner.Sample("b1", 42);
        Action a = () => RviVfxSigner.Assemble(draft, "s", "n");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.rvi.vfx|source-tensor-unsigned");
    }

    [Fact]
    public void Tamper_Aura_Breaks_Verify()
    {
        var r = Signed();
        RviVfxSigner.Verify(r with { AuraIntensity = 0.0 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Divine_Awe_Yields_Full_Aura()
    {
        var t = EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble("b-div", tension: 0.0, divinity: 1.0, grief: 0.0,
                intimacy: 0.0, awe: 1.0, fear: 0.0, hope: 0.0, warPressure: 0.0),
            D, E, N);
        var r = RviVfxSigner.Assemble(t, "s", "n");
        r.AuraIntensity.Should().Be(1.0);
    }

    [Fact]
    public void War_Fear_Yields_Full_Destruction()
    {
        var t = EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble("b-war", tension: 0.0, divinity: 0.0, grief: 0.0,
                intimacy: 0.0, awe: 0.0, fear: 1.0, hope: 0.0, warPressure: 1.0),
            D, E, N);
        var r = RviVfxSigner.Assemble(t, "s", "n");
        r.DestructionIntensity.Should().Be(1.0);
    }
}
