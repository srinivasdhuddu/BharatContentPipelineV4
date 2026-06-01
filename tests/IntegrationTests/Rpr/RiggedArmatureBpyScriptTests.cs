// Bharat Cinema OS - Epic I1 tests. RiggedArmatureBpyScript.
// Retires the bpy-script half of D9 by proving:
// - Generate(cms, erm, frames) emits deterministic Blender Python
//   source bound to G1 rig curves + G5a renderer biases,
// - Sign/Verify follow the charter kernel,
// - changing any input (cms, erm, frames) yields a different
//   script hash; replay yields byte-identical hash,
// - cross-binding (beat-id, source-tensor-hash) enforced with
//   namespaced reasons; both must be signed.

using System.Globalization;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Cms.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Erm.V1;
using SharedLibrary.Intelligence.Rpr.V1;
using Xunit;

namespace IntegrationTests.Rpr;

[Trait("Phase", "Real-Rpr-I1-BpyScript")]
public sealed class RiggedArmatureBpyScriptTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private static EnsEmotionalTensor SignedTensor(string beatId, double t = 0.6) =>
        EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble(beatId, t, 0.7, 0.4, 0.5, 0.6, 0.3, 0.5, 0.4),
            D, E, N);

    private static CmsRigCurveReceipt SignedCms(EnsEmotionalTensor tensor, string embodiment = "krishna") =>
        CmsRigCurveSigner.Sign(CmsRigCurveSigner.Assemble(tensor, embodiment), D, E, N);

    private static ErmRenderReceipt SignedErm(EnsEmotionalTensor tensor, string story = "T7KrishnaArjunaMythology") =>
        ErmRenderSigner.Sign(ErmRenderSigner.Assemble(tensor, story, "N13Sanskrit"), D, E, N);

    [Fact]
    public void Generate_signs_and_verifies()
    {
        var tensor = SignedTensor("beat-i1");
        var cms = SignedCms(tensor);
        var erm = SignedErm(tensor);

        var unsigned = RiggedArmatureBpyScript.Generate(cms, erm, framesPerBeat: 24);
        var signed = RiggedArmatureBpyScript.Sign(unsigned, D, E, N);

        RiggedArmatureBpyScript.Verify(signed, E, N).Should().BeTrue();
        signed.Schema.Should().Be(RiggedArmatureBpyScriptReceipt.SchemaTag);
        signed.BeatId.Should().Be("beat-i1");
        signed.EmbodimentId.Should().Be("krishna");
        signed.FramesPerBeat.Should().Be(24);
        signed.SourceCurveHashBlake2b.Should().Be(cms.CurveHashBlake2b);
        signed.SourceRenderHashBlake2b.Should().Be(erm.RenderHashBlake2b);
    }

    [Fact]
    public void Script_source_contains_required_python_anchors()
    {
        var tensor = SignedTensor("beat-i1");
        var cms = SignedCms(tensor);
        var erm = SignedErm(tensor);
        var receipt = RiggedArmatureBpyScript.Generate(cms, erm, 24);

        receipt.ScriptSource.Should().Contain("import bpy");
        receipt.ScriptSource.Should().Contain("BLENDER_EEVEE_NEXT");
        receipt.ScriptSource.Should().Contain("def main");
        receipt.ScriptSource.Should().Contain("CMS_SHOULDER_WEIGHT = " + cms.ShoulderWeight.ToString("F6", CultureInfo.InvariantCulture));
        receipt.ScriptSource.Should().Contain("ERM_LIGHTING_DIFFUSION = " + erm.LightingDiffusion.ToString("F6", CultureInfo.InvariantCulture));
        receipt.ScriptSource.Should().Contain("BEAT_ID = 'beat-i1'");
        receipt.ScriptSource.Should().Contain("EMBODIMENT_ID = 'krishna'");
        receipt.ScriptSource.Should().Contain("FRAMES_PER_BEAT = 24");
    }

    [Fact]
    public void Replay_is_byte_identical()
    {
        var tensor = SignedTensor("beat-i1");
        var cms = SignedCms(tensor);
        var erm = SignedErm(tensor);

        var a = RiggedArmatureBpyScript.Sign(RiggedArmatureBpyScript.Generate(cms, erm, 24), D, E, N);
        var b = RiggedArmatureBpyScript.Sign(RiggedArmatureBpyScript.Generate(cms, erm, 24), D, E, N);

        a.ScriptHashBlake2b.Should().Be(b.ScriptHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        a.ScriptSource.Should().Be(b.ScriptSource);
    }

    [Fact]
    public void Different_cms_changes_script_hash()
    {
        var tensorA = SignedTensor("beat-i1", 0.3);
        var tensorB = SignedTensor("beat-i1", 0.9);
        var erm = SignedErm(tensorA); // erm bound to tensorA so the only varying axis is cms
        var cmsA = SignedCms(tensorA);
        // CMS for B uses tensorA's hash so it cross-binds; mutate one axis to force script difference.
        var cmsB = cmsA with
        {
            ShoulderWeight = cmsA.ShoulderWeight + 0.1 > 1.0 ? cmsA.ShoulderWeight - 0.1 : cmsA.ShoulderWeight + 0.1,
            CurveHashBlake2b = "",
            SignatureHex = "",
        };
        var cmsBSigned = CmsRigCurveSigner.Sign(cmsB, D, E, N);

        var a = RiggedArmatureBpyScript.Sign(RiggedArmatureBpyScript.Generate(cmsA, erm, 24), D, E, N);
        var b = RiggedArmatureBpyScript.Sign(RiggedArmatureBpyScript.Generate(cmsBSigned, erm, 24), D, E, N);

        a.ScriptHashBlake2b.Should().NotBe(b.ScriptHashBlake2b);
        a.ScriptSource.Should().NotBe(b.ScriptSource);
    }

    [Fact]
    public void Different_erm_changes_script_hash()
    {
        var tensor = SignedTensor("beat-i1");
        var cms = SignedCms(tensor);
        var ermA = SignedErm(tensor);
        var ermB = ermA with
        {
            LightingDiffusion = ermA.LightingDiffusion + 0.1 > 1.0 ? ermA.LightingDiffusion - 0.1 : ermA.LightingDiffusion + 0.1,
            RenderHashBlake2b = "",
            SignatureHex = "",
        };
        var ermBSigned = ErmRenderSigner.Sign(ermB, D, E, N);

        var a = RiggedArmatureBpyScript.Sign(RiggedArmatureBpyScript.Generate(cms, ermA, 24), D, E, N);
        var b = RiggedArmatureBpyScript.Sign(RiggedArmatureBpyScript.Generate(cms, ermBSigned, 24), D, E, N);

        a.ScriptHashBlake2b.Should().NotBe(b.ScriptHashBlake2b);
    }

    [Fact]
    public void Different_frames_per_beat_changes_script_hash()
    {
        var tensor = SignedTensor("beat-i1");
        var cms = SignedCms(tensor);
        var erm = SignedErm(tensor);

        var a = RiggedArmatureBpyScript.Sign(RiggedArmatureBpyScript.Generate(cms, erm, 24), D, E, N);
        var b = RiggedArmatureBpyScript.Sign(RiggedArmatureBpyScript.Generate(cms, erm, 48), D, E, N);

        a.ScriptHashBlake2b.Should().NotBe(b.ScriptHashBlake2b);
        a.FramesPerBeat.Should().Be(24);
        b.FramesPerBeat.Should().Be(48);
    }

    [Fact]
    public void Hash_tamper_breaks_verification()
    {
        var tensor = SignedTensor("beat-i1");
        var cms = SignedCms(tensor);
        var erm = SignedErm(tensor);
        var signed = RiggedArmatureBpyScript.Sign(RiggedArmatureBpyScript.Generate(cms, erm, 24), D, E, N);

        var tampered = signed with { ScriptSource = signed.ScriptSource + "\n# tamper" };

        RiggedArmatureBpyScript.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Unsigned_cms_throws_with_namespace()
    {
        var tensor = SignedTensor("beat-i1");
        var cms = SignedCms(tensor) with { SignatureHex = "" };
        var erm = SignedErm(tensor);

        var act = () => RiggedArmatureBpyScript.Generate(cms, erm, 24);
        act.Should().Throw<System.InvalidOperationException>()
           .WithMessage("cinema.rpr.bpy|cms-unsigned");
    }

    [Fact]
    public void Unsigned_erm_throws_with_namespace()
    {
        var tensor = SignedTensor("beat-i1");
        var cms = SignedCms(tensor);
        var erm = SignedErm(tensor) with { SignatureHex = "" };

        var act = () => RiggedArmatureBpyScript.Generate(cms, erm, 24);
        act.Should().Throw<System.InvalidOperationException>()
           .WithMessage("cinema.rpr.bpy|erm-unsigned");
    }

    [Fact]
    public void Beat_id_mismatch_throws_with_namespace()
    {
        var tensorA = SignedTensor("beat-a");
        var tensorB = SignedTensor("beat-b");
        var cms = SignedCms(tensorA);
        var erm = SignedErm(tensorB);

        var act = () => RiggedArmatureBpyScript.Generate(cms, erm, 24);
        act.Should().Throw<System.InvalidOperationException>()
           .WithMessage("cinema.rpr.bpy|beat-id-mismatch");
    }

    [Fact]
    public void Source_tensor_hash_mismatch_throws_with_namespace()
    {
        var tensorA = SignedTensor("beat-i1", 0.3);
        var tensorB = SignedTensor("beat-i1", 0.9);
        var cms = SignedCms(tensorA);
        var erm = SignedErm(tensorB);

        var act = () => RiggedArmatureBpyScript.Generate(cms, erm, 24);
        act.Should().Throw<System.InvalidOperationException>()
           .WithMessage("cinema.rpr.bpy|source-tensor-hash-mismatch");
    }

    [Fact]
    public void Frames_below_min_throws_with_namespace()
    {
        var tensor = SignedTensor("beat-i1");
        var cms = SignedCms(tensor);
        var erm = SignedErm(tensor);

        var act = () => RiggedArmatureBpyScript.Generate(cms, erm, 0);
        act.Should().Throw<System.InvalidOperationException>()
           .WithMessage("cinema.rpr.bpy|frames-per-beat-out-of-range*");
    }

    [Fact]
    public void Frames_above_max_throws_with_namespace()
    {
        var tensor = SignedTensor("beat-i1");
        var cms = SignedCms(tensor);
        var erm = SignedErm(tensor);

        var act = () => RiggedArmatureBpyScript.Generate(cms, erm, 999);
        act.Should().Throw<System.InvalidOperationException>()
           .WithMessage("cinema.rpr.bpy|frames-per-beat-out-of-range*");
    }
}
