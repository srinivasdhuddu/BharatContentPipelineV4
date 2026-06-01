// E36 — Mythic Environment Intelligence (MEI).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Mei.V1;
using Xunit;

namespace IntegrationTests.Mei;

[Trait("Phase", "Real-Mei-E36")]
public sealed class MeiEnvironmentTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static EnsEmotionalTensor Tensor(string beat = "b1", long seed = 42) =>
        EnsEmotionalTensorSigner.Sign(EnsEmotionalTensorSigner.Sample(beat, seed), D, E, N);

    private static MeiEnvironmentReceipt Signed(string story = "founders-arc", string nativity = "bharat-classical") =>
        MeiEnvironmentSigner.Sign(MeiEnvironmentSigner.Assemble(Tensor(), story, nativity), D, E, N);

    [Fact]
    public void Signed_Verifies()
    {
        var r = Signed();
        MeiEnvironmentSigner.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(MeiEnvironmentReceipt.SchemaTag);
    }

    [Fact]
    public void All_Axes_Within_Unit_Interval()
    {
        var r = Signed();
        new[] { r.WindIntensity, r.ParticleDensity, r.VolumetricFogDensity, r.WaterTurbulence, r.LightDensity }
            .Should().OnlyContain(v => v >= 0.0 && v <= 1.0);
    }

    [Fact]
    public void Determinism()
    {
        var a = Signed();
        var b = Signed();
        a.EnvironmentHashBlake2b.Should().Be(b.EnvironmentHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Different_Story_Different_Env()
    {
        var a = Signed(story: "founders-arc");
        var b = Signed(story: "war-arc");
        a.EnvironmentHashBlake2b.Should().NotBe(b.EnvironmentHashBlake2b);
    }

    [Fact]
    public void Different_Nativity_Different_Env()
    {
        var a = Signed(nativity: "bharat-classical");
        var b = Signed(nativity: "bharat-folk");
        a.EnvironmentHashBlake2b.Should().NotBe(b.EnvironmentHashBlake2b);
    }

    [Fact]
    public void Carries_Source_Tensor_Hash()
    {
        var t = Tensor();
        var r = MeiEnvironmentSigner.Sign(MeiEnvironmentSigner.Assemble(t, "s", "n"), D, E, N);
        r.SourceTensorHashBlake2b.Should().Be(t.TensorHashBlake2b);
    }

    [Fact]
    public void Refuses_Empty_Story()
    {
        Action a = () => MeiEnvironmentSigner.Assemble(Tensor(), "", "n");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.mei.environment|story-axis-empty");
    }

    [Fact]
    public void Refuses_Empty_Nativity()
    {
        Action a = () => MeiEnvironmentSigner.Assemble(Tensor(), "s", "");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.mei.environment|nativity-axis-empty");
    }

    [Fact]
    public void Refuses_Unsigned_Source_Tensor()
    {
        var draft = EnsEmotionalTensorSigner.Sample("b1", 42);
        Action a = () => MeiEnvironmentSigner.Assemble(draft, "s", "n");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.mei.environment|source-tensor-unsigned");
    }

    [Fact]
    public void Tamper_Wind_Breaks_Verify()
    {
        var r = Signed();
        MeiEnvironmentSigner.Verify(r with { WindIntensity = 0.0 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void High_War_Yields_High_Wind()
    {
        var t = EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble("b-war", tension: 1.0, divinity: 0.0, grief: 0.0,
                intimacy: 0.0, awe: 0.0, fear: 0.0, hope: 0.0, warPressure: 1.0),
            D, E, N);
        var r = MeiEnvironmentSigner.Assemble(t, "s", "n");
        r.WindIntensity.Should().Be(1.0);
    }

    [Fact]
    public void High_Divinity_Hope_Yields_High_Light()
    {
        var t = EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble("b-div", tension: 0.0, divinity: 1.0, grief: 0.0,
                intimacy: 0.0, awe: 0.0, fear: 0.0, hope: 1.0, warPressure: 0.0),
            D, E, N);
        var r = MeiEnvironmentSigner.Assemble(t, "s", "n");
        r.LightDensity.Should().Be(1.0);
    }
}
