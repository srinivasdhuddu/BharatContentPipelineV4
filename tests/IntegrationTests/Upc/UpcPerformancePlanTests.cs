// E47 — Unified Performance Compiler (UPC).

using System;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Upc.V1;
using Xunit;

namespace IntegrationTests.Upc;

[Trait("Phase", "Real-Upc-E47")]
public sealed class UpcPerformancePlanTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string Rig = "RIGHASH";
    private const string Cam = "CAMHASH";
    private const string Env = "ENVHASH";
    private const string Bgm = "BGMHASH";
    private const string Vfx = "VFXHASH";
    private const string Lip = "LIPHASH";

    private static EnsEmotionalTensor Tensor(string beat = "b1", long seed = 42) =>
        EnsEmotionalTensorSigner.Sign(EnsEmotionalTensorSigner.Sample(beat, seed), D, E, N);

    [Fact]
    public void Signed_Verifies()
    {
        var r = UpcPerformancePlanSigner.Sign(
            UpcPerformancePlanSigner.Assemble("s1", "tamil-cinema", "emb1", Tensor(),
                Rig, Cam, Env, Bgm, Vfx, Lip), D, E, N);
        UpcPerformancePlanSigner.Verify(r, E, N).Should().BeTrue();
        r.Schema.Should().Be(UpcPerformancePlanReceipt.SchemaTag);
    }

    [Fact]
    public void Determinism_Same_Inputs_Same_Bundle()
    {
        var a = UpcPerformancePlanSigner.Sign(UpcPerformancePlanSigner.Assemble("s1", "n1", "e1", Tensor(), Rig, Cam, Env, Bgm, Vfx, Lip), D, E, N);
        var b = UpcPerformancePlanSigner.Sign(UpcPerformancePlanSigner.Assemble("s1", "n1", "e1", Tensor(), Rig, Cam, Env, Bgm, Vfx, Lip), D, E, N);
        a.PlanHashBlake2b.Should().Be(b.PlanHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
    }

    [Fact]
    public void Different_Component_Hash_Different_Plan()
    {
        var a = UpcPerformancePlanSigner.Sign(UpcPerformancePlanSigner.Assemble("s1", "n1", "e1", Tensor(), Rig, Cam, Env, Bgm, Vfx, Lip), D, E, N);
        var b = UpcPerformancePlanSigner.Sign(UpcPerformancePlanSigner.Assemble("s1", "n1", "e1", Tensor(), Rig, "DIFFERENT", Env, Bgm, Vfx, Lip), D, E, N);
        a.PlanHashBlake2b.Should().NotBe(b.PlanHashBlake2b);
    }

    [Fact]
    public void Bundles_All_Six_Component_Hashes()
    {
        var r = UpcPerformancePlanSigner.Assemble("s1", "n1", "e1", Tensor(), Rig, Cam, Env, Bgm, Vfx, Lip);
        r.RigCurvesHashBlake2b.Should().Be(Rig);
        r.CameraPathHashBlake2b.Should().Be(Cam);
        r.EnvironmentHashBlake2b.Should().Be(Env);
        r.BgmStemsHashBlake2b.Should().Be(Bgm);
        r.VfxCuesHashBlake2b.Should().Be(Vfx);
        r.LipsyncCurvesHashBlake2b.Should().Be(Lip);
    }

    [Fact]
    public void Carries_Source_Tensor_Hash()
    {
        var t = Tensor();
        var r = UpcPerformancePlanSigner.Assemble("s1", "n1", "e1", t, Rig, Cam, Env, Bgm, Vfx, Lip);
        r.SourceTensorHashBlake2b.Should().Be(t.TensorHashBlake2b);
    }

    [Fact]
    public void Refuses_Empty_StoryNode()
    {
        Action a = () => UpcPerformancePlanSigner.Assemble("", "n1", "e1", Tensor(), Rig, Cam, Env, Bgm, Vfx, Lip);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.upc.plan|story-node-empty");
    }

    [Fact]
    public void Refuses_Empty_NativityLane()
    {
        Action a = () => UpcPerformancePlanSigner.Assemble("s1", "", "e1", Tensor(), Rig, Cam, Env, Bgm, Vfx, Lip);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.upc.plan|nativity-lane-empty");
    }

    [Fact]
    public void Refuses_Empty_Embodiment()
    {
        Action a = () => UpcPerformancePlanSigner.Assemble("s1", "n1", "", Tensor(), Rig, Cam, Env, Bgm, Vfx, Lip);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.upc.plan|embodiment-id-empty");
    }

    [Fact]
    public void Refuses_Unsigned_Source_Tensor()
    {
        var draft = EnsEmotionalTensorSigner.Sample("b1", 42);
        Action a = () => UpcPerformancePlanSigner.Assemble("s1", "n1", "e1", draft, Rig, Cam, Env, Bgm, Vfx, Lip);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.upc.plan|source-tensor-unsigned");
    }

    [Fact]
    public void Refuses_Empty_Rig_Hash()
    {
        Action a = () => UpcPerformancePlanSigner.Assemble("s1", "n1", "e1", Tensor(), "", Cam, Env, Bgm, Vfx, Lip);
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.upc.plan|rig-curves-hash-empty");
    }

    [Fact]
    public void Refuses_Empty_Lipsync_Hash()
    {
        Action a = () => UpcPerformancePlanSigner.Assemble("s1", "n1", "e1", Tensor(), Rig, Cam, Env, Bgm, Vfx, "");
        a.Should().Throw<InvalidOperationException>().WithMessage("cinema.upc.plan|lipsync-curves-hash-empty");
    }

    [Fact]
    public void Tamper_Component_Hash_Breaks_Verify()
    {
        var r = UpcPerformancePlanSigner.Sign(UpcPerformancePlanSigner.Assemble("s1", "n1", "e1", Tensor(), Rig, Cam, Env, Bgm, Vfx, Lip), D, E, N);
        UpcPerformancePlanSigner.Verify(r with { BgmStemsHashBlake2b = "TAMPERED" }, E, N).Should().BeFalse();
    }
}
