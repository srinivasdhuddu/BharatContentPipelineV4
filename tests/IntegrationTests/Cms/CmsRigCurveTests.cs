// E35 — Cinematic Muscle System (CMS).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cms.V1;
using SharedLibrary.Intelligence.Ens.V1;
using Xunit;

namespace IntegrationTests.Cms;

[Trait("Phase", "Real-Cms-E35")]
public sealed class CmsRigCurveTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static EnsEmotionalTensor Tensor(string beat = "b1", long seed = 42) =>
        EnsEmotionalTensorSigner.Sign(EnsEmotionalTensorSigner.Sample(beat, seed), D, E, N);

    private static CmsRigCurveReceipt Signed(string emb = "emb-hero") =>
        CmsRigCurveSigner.Sign(CmsRigCurveSigner.Assemble(Tensor(), emb), D, E, N);

    [Fact]
    public void Signed_Verifies()
    {
        var r = Signed();
        CmsRigCurveSigner.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(CmsRigCurveReceipt.SchemaTag);
    }

    [Fact]
    public void All_Axes_Within_Unit_Interval()
    {
        var r = Signed();
        new[] { r.ShoulderWeight, r.BreathingDepth, r.EyeFixation, r.GestureHesitation, r.BalanceInstability }
            .Should().OnlyContain(v => v >= 0.0 && v <= 1.0);
    }

    [Fact]
    public void Determinism()
    {
        var a = Signed();
        var b = Signed();
        a.CurveHashBlake2b.Should().Be(b.CurveHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Different_Tensor_Different_Curve()
    {
        var a = CmsRigCurveSigner.Sign(CmsRigCurveSigner.Assemble(Tensor("b1", 42), "emb"), D, E, N);
        var b = CmsRigCurveSigner.Sign(CmsRigCurveSigner.Assemble(Tensor("b1", 43), "emb"), D, E, N);
        a.CurveHashBlake2b.Should().NotBe(b.CurveHashBlake2b);
    }

    [Fact]
    public void Different_Embodiment_Different_Curve()
    {
        var t = Tensor();
        var a = CmsRigCurveSigner.Sign(CmsRigCurveSigner.Assemble(t, "emb-A"), D, E, N);
        var b = CmsRigCurveSigner.Sign(CmsRigCurveSigner.Assemble(t, "emb-B"), D, E, N);
        a.CurveHashBlake2b.Should().NotBe(b.CurveHashBlake2b);
    }

    [Fact]
    public void Carries_Source_Tensor_Hash()
    {
        var t = Tensor();
        var r = CmsRigCurveSigner.Sign(CmsRigCurveSigner.Assemble(t, "emb"), D, E, N);
        r.SourceTensorHashBlake2b.Should().Be(t.TensorHashBlake2b);
    }

    [Fact]
    public void Refuses_Empty_Embodiment()
    {
        Action a = () => CmsRigCurveSigner.Assemble(Tensor(), "");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cms.rigcurve|embodiment-id-empty");
    }

    [Fact]
    public void Refuses_Unsigned_Source_Tensor()
    {
        var draft = EnsEmotionalTensorSigner.Sample("b1", 42);
        Action a = () => CmsRigCurveSigner.Assemble(draft, "emb");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.cms.rigcurve|source-tensor-unsigned");
    }

    [Fact]
    public void Refuses_Null_Tensor()
    {
        Action a = () => CmsRigCurveSigner.Assemble(null!, "emb");
        a.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Tamper_Axis_Breaks_Verify()
    {
        var r = Signed();
        CmsRigCurveSigner.Verify(r with { ShoulderWeight = 0.0 }, E, N).Should().BeFalse();
    }

    [Fact]
    public void High_Grief_Tensor_Yields_High_Shoulder_Weight()
    {
        var manual = EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble("b-grief", tension: 0.1, divinity: 0.1, grief: 1.0,
                intimacy: 0.1, awe: 0.1, fear: 0.1, hope: 0.5, warPressure: 0.0),
            D, E, N);
        var r = CmsRigCurveSigner.Assemble(manual, "emb");
        r.ShoulderWeight.Should().BeGreaterThan(0.5);
    }

    [Fact]
    public void High_Awe_Divinity_Yields_High_Eye_Fixation()
    {
        var manual = EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble("b-awe", tension: 0.0, divinity: 1.0, grief: 0.0,
                intimacy: 0.0, awe: 1.0, fear: 0.0, hope: 0.5, warPressure: 0.0),
            D, E, N);
        var r = CmsRigCurveSigner.Assemble(manual, "emb");
        r.EyeFixation.Should().Be(1.0);
    }
}
