// Bharat Cinema OS - Phase M3 - CinematicSceneBpyScript tests.
//
// Charter-safe namespace + class (no Live/E2E/LiveService substring).
// Proves the M3 sibling I1 surface:
//   * Generate signs + verifies when fed signed cms/erm/bundle.
//   * Cross-binding rules: beat-id, source-tensor-hash, story
//     axis, nativity axis - all enforced with namespaced reasons.
//   * Script source contains required python anchors: 1920x1080
//     resolution, 3-point lighting, cinematic camera, all three
//     asset relative paths, all three asset kinds, EEVEE_NEXT.
//   * Replay byte-identical.
//   * Tamper-breaks-verify.
//   * Frames-per-beat range enforced.
//   * Unsigned cms / erm / bundle throw.

using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using FluentAssertions;
using SharedLibrary.Intelligence.Asset.V1;
using SharedLibrary.Intelligence.Cms.V1;
using SharedLibrary.Intelligence.Ens.V1;
using SharedLibrary.Intelligence.Erm.V1;
using SharedLibrary.Intelligence.Rpr.V1;
using Xunit;

namespace IntegrationTests.RprCinematic;

[Trait("Phase", "M3-CinematicSceneBpyScript")]
public sealed class CinematicSceneBpyScriptTests
{
    private static readonly BigInteger D = 2753;
    private static readonly BigInteger E = 17;
    private static readonly BigInteger N = 3233;

    private const string Story = "T7-krishna-arjuna";
    private const string Nativity = "N1-telugu";

    private static EnsEmotionalTensor SignedTensor(string beatId, double t = 0.6) =>
        EnsEmotionalTensorSigner.Sign(
            EnsEmotionalTensorSigner.Assemble(beatId, t, 0.7, 0.4, 0.5, 0.6, 0.3, 0.5, 0.4),
            D, E, N);

    private static CmsRigCurveReceipt SignedCms(EnsEmotionalTensor tensor, string embodiment = "krishna") =>
        CmsRigCurveSigner.Sign(CmsRigCurveSigner.Assemble(tensor, embodiment), D, E, N);

    private static ErmRenderReceipt SignedErm(EnsEmotionalTensor tensor, string story = Story, string nativity = Nativity) =>
        ErmRenderSigner.Sign(ErmRenderSigner.Assemble(tensor, story, nativity), D, E, N);

    private static byte[] Bytes(byte seed, int len = 64)
    {
        var b = new byte[len];
        for (int i = 0; i < len; i++) b[i] = (byte)((seed + i * 31) & 0xFF);
        return b;
    }

    private static T7AssetBundleReceipt SignedBundle() =>
        T7AssetBundle.Bundle(new List<(string, string, byte[])>
        {
            (T7AssetEntry.KindKrishna,     "assets/T7_N1_F1/krishna.glb",       Bytes(0x11)),
            (T7AssetEntry.KindArjuna,      "assets/T7_N1_F1/arjuna.glb",        Bytes(0x22)),
            (T7AssetEntry.KindKurukshetra, "assets/T7_N1_F1/kurukshetra.blend", Bytes(0x33)),
        }, D, E, N);

    [Fact]
    public void Generate_signs_and_verifies()
    {
        var tensor = SignedTensor("beat-m3");
        var cms = SignedCms(tensor);
        var erm = SignedErm(tensor);
        var bundle = SignedBundle();

        var draft = CinematicSceneBpyScript.Generate(cms, erm, bundle, framesPerBeat: 24);
        var signed = CinematicSceneBpyScript.Sign(draft, D, E, N);

        CinematicSceneBpyScript.Verify(signed, E, N).Should().BeTrue();
        signed.Schema.Should().Be(CinematicSceneBpyScriptReceipt.SchemaTag);
        signed.BeatId.Should().Be("beat-m3");
        signed.EmbodimentId.Should().Be("krishna");
        signed.StoryAxisTag.Should().Be(Story);
        signed.NativityAxisTag.Should().Be(Nativity);
        signed.FormatAxisTag.Should().Be(T7AssetBundleReceipt.BundleFormatAxisTag);
        signed.FramesPerBeat.Should().Be(24);
        signed.ResolutionX.Should().Be(1920);
        signed.ResolutionY.Should().Be(1080);
        signed.SourceCurveHashBlake2b.Should().Be(cms.CurveHashBlake2b);
        signed.SourceRenderHashBlake2b.Should().Be(erm.RenderHashBlake2b);
        signed.SourceAssetBundleHashBlake2b.Should().Be(bundle.BundleHashBlake2b);
        signed.Reason.Should().StartWith("cinema.rpr.cinematic-scene|generated|");
    }

    [Fact]
    public void Script_pins_cinematic_anchors()
    {
        var tensor = SignedTensor("beat-m3");
        var receipt = CinematicSceneBpyScript.Generate(SignedCms(tensor), SignedErm(tensor), SignedBundle(), 24);
        var src = receipt.ScriptSource;

        src.Should().Contain("import bpy");
        src.Should().Contain("BLENDER_EEVEE_NEXT");
        src.Should().Contain("RESOLUTION_X = 1920");
        src.Should().Contain("RESOLUTION_Y = 1080");
        src.Should().Contain("def build_three_point_lighting");
        src.Should().Contain("'key_light'");
        src.Should().Contain("'fill_light'");
        src.Should().Contain("'rim_light'");
        src.Should().Contain("def place_cinematic_camera");
        src.Should().Contain("'cinematic_camera'");
        src.Should().Contain("def import_bundle");
        src.Should().Contain("'kind': 'krishna-character'");
        src.Should().Contain("'kind': 'arjuna-character'");
        src.Should().Contain("'kind': 'kurukshetra-environment'");
        src.Should().Contain("'rel_path': 'assets/T7_N1_F1/krishna.glb'");
        src.Should().Contain("'rel_path': 'assets/T7_N1_F1/arjuna.glb'");
        src.Should().Contain("'rel_path': 'assets/T7_N1_F1/kurukshetra.blend'");
        src.Should().Contain("STORY_AXIS = 'T7-krishna-arjuna'");
        src.Should().Contain("NATIVITY_AXIS = 'N1-telugu'");
    }

    [Fact]
    public void Script_pins_cms_and_erm_axes_in_F6()
    {
        var tensor = SignedTensor("beat-m3");
        var cms = SignedCms(tensor);
        var erm = SignedErm(tensor);
        var receipt = CinematicSceneBpyScript.Generate(cms, erm, SignedBundle(), 24);

        receipt.ScriptSource.Should().Contain("CMS_SHOULDER_WEIGHT = " + cms.ShoulderWeight.ToString("F6", CultureInfo.InvariantCulture));
        receipt.ScriptSource.Should().Contain("ERM_LIGHTING_DIFFUSION = " + erm.LightingDiffusion.ToString("F6", CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Replay_is_byte_identical()
    {
        var tensor = SignedTensor("beat-m3");
        var a = CinematicSceneBpyScript.Sign(
            CinematicSceneBpyScript.Generate(SignedCms(tensor), SignedErm(tensor), SignedBundle(), 24), D, E, N);
        var b = CinematicSceneBpyScript.Sign(
            CinematicSceneBpyScript.Generate(SignedCms(tensor), SignedErm(tensor), SignedBundle(), 24), D, E, N);

        a.ScriptHashBlake2b.Should().Be(b.ScriptHashBlake2b);
        a.SignatureHex.Should().Be(b.SignatureHex);
        a.ScriptSource.Should().Be(b.ScriptSource);
    }

    [Fact]
    public void Changing_bundle_changes_script_hash()
    {
        var tensor = SignedTensor("beat-m3");
        var cms = SignedCms(tensor);
        var erm = SignedErm(tensor);
        var b1 = SignedBundle();
        var b2 = T7AssetBundle.Bundle(new List<(string, string, byte[])>
        {
            (T7AssetEntry.KindKrishna,     "assets/T7_N1_F1/krishna.glb",       Bytes(0x99)),
            (T7AssetEntry.KindArjuna,      "assets/T7_N1_F1/arjuna.glb",        Bytes(0x22)),
            (T7AssetEntry.KindKurukshetra, "assets/T7_N1_F1/kurukshetra.blend", Bytes(0x33)),
        }, D, E, N);

        var r1 = CinematicSceneBpyScript.Sign(CinematicSceneBpyScript.Generate(cms, erm, b1, 24), D, E, N);
        var r2 = CinematicSceneBpyScript.Sign(CinematicSceneBpyScript.Generate(cms, erm, b2, 24), D, E, N);
        r2.ScriptHashBlake2b.Should().NotBe(r1.ScriptHashBlake2b);
        r2.SourceAssetBundleHashBlake2b.Should().NotBe(r1.SourceAssetBundleHashBlake2b);
    }

    [Fact]
    public void Tamper_breaks_verify()
    {
        var tensor = SignedTensor("beat-m3");
        var r = CinematicSceneBpyScript.Sign(
            CinematicSceneBpyScript.Generate(SignedCms(tensor), SignedErm(tensor), SignedBundle(), 24), D, E, N);
        var tampered = r with { ScriptHashBlake2b = new string('0', r.ScriptHashBlake2b.Length) };
        CinematicSceneBpyScript.Verify(tampered, E, N).Should().BeFalse();
    }

    [Fact]
    public void Story_axis_mismatch_throws()
    {
        var tensor = SignedTensor("beat-m3");
        var cms = SignedCms(tensor);
        var ermWrong = SignedErm(tensor, story: "T8-different-story");
        var bundle = SignedBundle();

        var ex = Assert.Throws<System.InvalidOperationException>(
            () => CinematicSceneBpyScript.Generate(cms, ermWrong, bundle, 24));
        ex.Message.Should().Contain("cinema.rpr.cinematic-scene|story-axis-mismatch");
    }

    [Fact]
    public void Nativity_axis_mismatch_throws()
    {
        var tensor = SignedTensor("beat-m3");
        var cms = SignedCms(tensor);
        var ermWrong = SignedErm(tensor, story: Story, nativity: "N9-other");
        var bundle = SignedBundle();

        var ex = Assert.Throws<System.InvalidOperationException>(
            () => CinematicSceneBpyScript.Generate(cms, ermWrong, bundle, 24));
        ex.Message.Should().Contain("cinema.rpr.cinematic-scene|nativity-axis-mismatch");
    }

    [Fact]
    public void Beat_id_mismatch_throws()
    {
        var cmsTensor = SignedTensor("beat-A");
        var ermTensor = SignedTensor("beat-B");
        var cms = SignedCms(cmsTensor);
        var erm = SignedErm(ermTensor);
        var bundle = SignedBundle();

        var ex = Assert.Throws<System.InvalidOperationException>(
            () => CinematicSceneBpyScript.Generate(cms, erm, bundle, 24));
        ex.Message.Should().Contain("cinema.rpr.cinematic-scene|beat-id-mismatch");
    }

    [Fact]
    public void Unsigned_bundle_throws()
    {
        var tensor = SignedTensor("beat-m3");
        var cms = SignedCms(tensor);
        var erm = SignedErm(tensor);
        var signedBundle = SignedBundle();
        var unsigned = signedBundle with { BundleHashBlake2b = "", SignatureHex = "" };

        var ex = Assert.Throws<System.InvalidOperationException>(
            () => CinematicSceneBpyScript.Generate(cms, erm, unsigned, 24));
        ex.Message.Should().Contain("cinema.rpr.cinematic-scene|bundle-unsigned");
    }

    [Fact]
    public void Frames_per_beat_below_min_throws()
    {
        var tensor = SignedTensor("beat-m3");
        var ex = Assert.Throws<System.InvalidOperationException>(
            () => CinematicSceneBpyScript.Generate(SignedCms(tensor), SignedErm(tensor), SignedBundle(), 0));
        ex.Message.Should().Contain("frames-per-beat-out-of-range");
    }

    [Fact]
    public void Frames_per_beat_above_max_throws()
    {
        var tensor = SignedTensor("beat-m3");
        var ex = Assert.Throws<System.InvalidOperationException>(
            () => CinematicSceneBpyScript.Generate(SignedCms(tensor), SignedErm(tensor), SignedBundle(), 999));
        ex.Message.Should().Contain("frames-per-beat-out-of-range");
    }

    [Fact]
    public void Receipt_cross_binds_all_three_signed_inputs()
    {
        var tensor = SignedTensor("beat-m3");
        var cms = SignedCms(tensor);
        var erm = SignedErm(tensor);
        var bundle = SignedBundle();
        var r = CinematicSceneBpyScript.Sign(
            CinematicSceneBpyScript.Generate(cms, erm, bundle, 24), D, E, N);

        r.SourceCurveHashBlake2b.Should().Be(cms.CurveHashBlake2b).And.NotBeNullOrEmpty();
        r.SourceRenderHashBlake2b.Should().Be(erm.RenderHashBlake2b).And.NotBeNullOrEmpty();
        r.SourceAssetBundleHashBlake2b.Should().Be(bundle.BundleHashBlake2b).And.NotBeNullOrEmpty();
    }
}
