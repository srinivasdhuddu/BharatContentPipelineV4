// E39 — Cinematic Memory Residue (CMR).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cmr.V1;
using SharedLibrary.Intelligence.Ens.V1;
using Xunit;

namespace IntegrationTests.Cmr;

[Trait("Phase", "Real-Cmr-E39")]
public sealed class CmrResidueTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static EnsEmotionalTensor Tensor(string beat = "b1", long seed = 42) =>
        EnsEmotionalTensorSigner.Sign(EnsEmotionalTensorSigner.Sample(beat, seed), D, E, N);

    private static CmrResidueReceipt Signed(string story = "founders-arc", string nativity = "bharat-classical") =>
        CmrResidueSigner.Sign(CmrResidueSigner.Assemble(Tensor(), story, nativity), D, E, N);

    [Fact]
    public void Signed_Verifies()
    {
        var r = Signed();
        CmrResidueSigner.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(CmrResidueReceipt.SchemaTag);
    }

    [Fact]
    public void All_Axes_Within_Unit_Interval()
    {
        var r = Signed();
        new[] { r.PacingSlowdown, r.PaletteDesaturation, r.MusicRestraint, r.BiasMagnitude }
            .Should().OnlyContain(v => v >= 0.0 && v <= 1.0);
    }

    [Fact]
    public void Determinism()
    {
        var a = Signed();
        var b = Signed();
        a.ResidueHashBlake2b.Should().Be(b.ResidueHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Different_Story_Different_Residue()
    {
        var a = Signed(story: "founders-arc");
        var b = Signed(story: "war-arc");
        a.ResidueHashBlake2b.Should().NotBe(b.ResidueHashBlake2b);
    }

    [Fact]
    public void Carries_Source_Tensor_Hash()
    {
        var t = Tensor();
        var r = CmrResidueSigner.Sign(CmrResidueSigner.Assemble(t, "s", "n"), D, E, N);
        r.SourceTensorHashBlake2b.Should().Be(t.TensorHashBlake2b);
        r.SourceBeatId.Should().Be(t.BeatId);
    }

    [Fact]
    public void Refuses_Empty_Story()
    {
        Action a = () => CmrResidueSigner.Assemble(Tensor(), "", "n");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cmr.residue|story-axis-empty");
    }

    [Fact]
    public void Refuses_Empty_Nativity()
    {
        Action a = () => CmrResidueSigner.Assemble(Tensor(), "s", "");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cmr.residue|nativity-axis-empty");
    }

    [Fact]
    public void Refuses_Unsigned_Source_Tensor()
    {
        var draft = EnsEmotionalTensorSigner.Sample("b1", 42);
        Action a = () => CmrResidueSigner.Assemble(draft, "s", "n");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cmr.residue|source-tensor-unsigned");
    }

    [Fact]
    public void Tamper_Pacing_Breaks_Verify()
    {
        var r = Signed();
        CmrResidueSigner.Verify(r with { PacingSlowdown = 0.0 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void Tragedy_Yields_Slow_Pacing_And_Desaturated_Palette()
    {
        var t = EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble("b-tragedy", tension: 0.5, divinity: 0.0, grief: 1.0,
                intimacy: 0.0, awe: 0.0, fear: 1.0, hope: 0.0, warPressure: 1.0),
            D, E, N);
        var r = CmrResidueSigner.Assemble(t, "s", "n");
        r.PacingSlowdown.Should().Be(1.0);
        r.PaletteDesaturation.Should().Be(1.0);
        r.BiasMagnitude.Should().Be(1.0);
    }

    [Fact]
    public void Calm_Beat_Yields_Low_Bias()
    {
        var t = EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble("b-calm", tension: 0.0, divinity: 1.0, grief: 0.0,
                intimacy: 1.0, awe: 1.0, fear: 0.0, hope: 1.0, warPressure: 0.0),
            D, E, N);
        var r = CmrResidueSigner.Assemble(t, "s", "n");
        r.BiasMagnitude.Should().Be(0.0);
    }
}
