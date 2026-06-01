// Bharat Cinema OS - Phase M3 - CinematicSceneBpyScript.
//
// Pure-static kernel. Consumes a signed G1 CmsRigCurveReceipt
// (biomechanics axes) + signed G5a ErmRenderReceipt (renderer
// biases) + signed M2 T7AssetBundleReceipt (manifest of three
// real assets under the locked T7/N1/F1 cell) and emits a
// deterministic Blender Python source that imports those assets,
// builds 3-point cinematic lighting, places a cinematic camera,
// and renders at 1920x1080.
//
// This is the additive M3 sibling of RiggedArmatureBpyScript;
// the original 13-fact I1 surface stays byte-stable.
//
// Vow 8 honesty:
//   * The script is deterministic + signed, but it does NOT
//     prove the rendered still is "real-world attractive". That
//     judgement belongs to the M7 Sreeni-eyeball gate and the
//     M9 UAT verbatim acceptance.
//   * Asset bytes flow through M2's manifest contract; this
//     primitive only references them by relative path.
//
// Reason-trace Ns = "cinema.rpr.cinematic-scene".

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Asset.V1;
using SharedLibrary.Intelligence.Cms.V1;
using SharedLibrary.Intelligence.Erm.V1;
using SharedLibrary.Intelligence.PilotStory.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Rpr.V1;

public static class CinematicSceneBpyScript
{
    public const string Ns = "cinema.rpr.cinematic-scene";
    public const int MinFramesPerBeat = 1;
    public const int MaxFramesPerBeat = 240;

    public static CinematicSceneBpyScriptReceipt Generate(
        CmsRigCurveReceipt cms,
        ErmRenderReceipt erm,
        T7AssetBundleReceipt bundle,
        int framesPerBeat)
    {
        ArgumentNullException.ThrowIfNull(cms);
        ArgumentNullException.ThrowIfNull(erm);
        ArgumentNullException.ThrowIfNull(bundle);

        if (string.IsNullOrEmpty(cms.CurveHashBlake2b) || string.IsNullOrEmpty(cms.SignatureHex))
            throw new InvalidOperationException(Reason("cms-unsigned"));
        if (string.IsNullOrEmpty(erm.RenderHashBlake2b) || string.IsNullOrEmpty(erm.SignatureHex))
            throw new InvalidOperationException(Reason("erm-unsigned"));
        if (string.IsNullOrEmpty(bundle.BundleHashBlake2b) || string.IsNullOrEmpty(bundle.SignatureHex))
            throw new InvalidOperationException(Reason("bundle-unsigned"));
        if (string.IsNullOrWhiteSpace(cms.BeatId))
            throw new InvalidOperationException(Reason("cms-beat-id-empty"));
        if (string.IsNullOrWhiteSpace(cms.EmbodimentId))
            throw new InvalidOperationException(Reason("cms-embodiment-id-empty"));
        if (!string.Equals(cms.BeatId, erm.BeatId, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("beat-id-mismatch"));
        if (!string.Equals(cms.SourceTensorHashBlake2b, erm.SourceTensorHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Reason("source-tensor-hash-mismatch"));
        if (!string.Equals(erm.StoryAxisTag, bundle.StoryAxisTag, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason($"story-axis-mismatch|erm={erm.StoryAxisTag}|bundle={bundle.StoryAxisTag}"));
        if (!string.Equals(erm.NativityAxisTag, bundle.NativityAxisTag, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason($"nativity-axis-mismatch|erm={erm.NativityAxisTag}|bundle={bundle.NativityAxisTag}"));
        if (framesPerBeat < MinFramesPerBeat || framesPerBeat > MaxFramesPerBeat)
            throw new InvalidOperationException(Reason($"frames-per-beat-out-of-range|frames={framesPerBeat}|min={MinFramesPerBeat}|max={MaxFramesPerBeat}"));
        if (bundle.Entries.Length != T7AssetBundleReceipt.RequiredEntryCount)
            throw new InvalidOperationException(Reason($"bundle-entry-count-unexpected|observed={bundle.Entries.Length}|required={T7AssetBundleReceipt.RequiredEntryCount}"));

        var source = EmitScript(cms, erm, bundle, framesPerBeat);

        return new CinematicSceneBpyScriptReceipt(
            Schema: CinematicSceneBpyScriptReceipt.SchemaTag,
            BeatId: cms.BeatId,
            EmbodimentId: cms.EmbodimentId,
            StoryAxisTag: bundle.StoryAxisTag,
            NativityAxisTag: bundle.NativityAxisTag,
            FormatAxisTag: bundle.FormatAxisTag,
            FramesPerBeat: framesPerBeat,
            ResolutionX: CinematicSceneBpyScriptReceipt.CinemaResolutionX,
            ResolutionY: CinematicSceneBpyScriptReceipt.CinemaResolutionY,
            ScriptSource: source,
            SourceCurveHashBlake2b: cms.CurveHashBlake2b,
            SourceRenderHashBlake2b: erm.RenderHashBlake2b,
            SourceAssetBundleHashBlake2b: bundle.BundleHashBlake2b,
            ScriptHashBlake2b: "",
            Reason: Reason($"generated|frames={framesPerBeat.ToString(CultureInfo.InvariantCulture)}|res={CinematicSceneBpyScriptReceipt.CinemaResolutionX}x{CinematicSceneBpyScriptReceipt.CinemaResolutionY}"),
            SignatureHex: "");
    }

    private static string EmitScript(
        CmsRigCurveReceipt cms,
        ErmRenderReceipt erm,
        T7AssetBundleReceipt bundle,
        int framesPerBeat)
    {
        var sb = new StringBuilder(4096);
        void L(string s) => sb.Append(s).Append('\n');

        L("# Bharat Cinema OS - M3 deterministic cinematic-scene bpy script");
        L("# Ns: " + Ns);
        L("# BeatId: " + cms.BeatId);
        L("# EmbodimentId: " + cms.EmbodimentId);
        L("# StoryAxis: " + bundle.StoryAxisTag);
        L("# NativityAxis: " + bundle.NativityAxisTag);
        L("# FormatAxis: " + bundle.FormatAxisTag);
        L("# SourceCurveHash: " + cms.CurveHashBlake2b);
        L("# SourceRenderHash: " + erm.RenderHashBlake2b);
        L("# SourceAssetBundleHash: " + bundle.BundleHashBlake2b);
        L("import bpy");
        L("import math");
        L("import os");
        L("");
        L("BEAT_ID = " + Quote(cms.BeatId));
        L("EMBODIMENT_ID = " + Quote(cms.EmbodimentId));
        L("STORY_AXIS = " + Quote(bundle.StoryAxisTag));
        L("NATIVITY_AXIS = " + Quote(bundle.NativityAxisTag));
        L("FORMAT_AXIS = " + Quote(bundle.FormatAxisTag));
        L("FRAMES_PER_BEAT = " + framesPerBeat.ToString(CultureInfo.InvariantCulture));
        L("RESOLUTION_X = " + CinematicSceneBpyScriptReceipt.CinemaResolutionX.ToString(CultureInfo.InvariantCulture));
        L("RESOLUTION_Y = " + CinematicSceneBpyScriptReceipt.CinemaResolutionY.ToString(CultureInfo.InvariantCulture));
        L("");
        L("# CMS biomechanics axes (G1) - drive rig pose, not root location");
        L("CMS_SHOULDER_WEIGHT = " + F(cms.ShoulderWeight));
        L("CMS_BREATHING_DEPTH = " + F(cms.BreathingDepth));
        L("CMS_EYE_FIXATION = " + F(cms.EyeFixation));
        L("CMS_GESTURE_HESITATION = " + F(cms.GestureHesitation));
        L("CMS_BALANCE_INSTABILITY = " + F(cms.BalanceInstability));
        L("");
        L("# ERM renderer biases (G5a)");
        L("ERM_LIGHTING_DIFFUSION = " + F(erm.LightingDiffusion));
        L("ERM_SHADOW_STABILITY = " + F(erm.ShadowStability));
        L("ERM_COLOR_BREATHING = " + F(erm.ColorBreathing));
        L("ERM_DEPTH_FALLOFF = " + F(erm.DepthFalloff));
        L("");
        L("# T7 asset bundle entries (M2) - ordered Ordinal by Kind");
        L("ASSET_ENTRIES = [");
        foreach (var e in bundle.Entries)
        {
            L("    {"
              + "'kind': " + Quote(e.Kind)
              + ", 'rel_path': " + Quote(e.RelativePath)
              + ", 'size_bytes': " + e.SizeBytes.ToString(CultureInfo.InvariantCulture)
              + ", 'hash_blake2b': " + Quote(e.HashBlake2b)
              + "},");
        }
        L("]");
        L("");
        L("def reset_scene():");
        L("    bpy.ops.wm.read_factory_settings(use_empty=True)");
        L("    bpy.context.scene.frame_start = 1");
        L("    bpy.context.scene.frame_end = FRAMES_PER_BEAT");
        L("");
        L("def import_asset(full_path):");
        L("    ext = os.path.splitext(full_path)[1].lower()");
        L("    if ext in ('.glb', '.gltf'):");
        L("        bpy.ops.import_scene.gltf(filepath=full_path)");
        L("    elif ext == '.fbx':");
        L("        bpy.ops.import_scene.fbx(filepath=full_path)");
        L("    elif ext == '.obj':");
        L("        bpy.ops.wm.obj_import(filepath=full_path)");
        L("    elif ext == '.blend':");
        L("        with bpy.data.libraries.load(full_path, link=False) as (src, dst):");
        L("            dst.objects = list(src.objects)");
        L("        for obj in dst.objects:");
        L("            if obj is not None:");
        L("                bpy.context.scene.collection.objects.link(obj)");
        L("    else:");
        L("        raise RuntimeError('cinema.rpr.cinematic-scene|unsupported-asset-ext|' + ext)");
        L("");
        L("def import_bundle(asset_root):");
        L("    imported = []");
        L("    for entry in ASSET_ENTRIES:");
        L("        full = os.path.join(asset_root, entry['rel_path'])");
        L("        before = set(bpy.context.scene.collection.all_objects.keys())");
        L("        import_asset(full)");
        L("        after = set(bpy.context.scene.collection.all_objects.keys())");
        L("        new_names = sorted(after - before)");
        L("        imported.append({'kind': entry['kind'], 'objects': new_names})");
        L("    return imported");
        L("");
        L("def apply_cms_pose(imported):");
        L("    # CMS axes drive rig pose; we set per-armature euler + scale.");
        L("    # Hesitation -> slight rotation; shoulder weight -> down-tilt;");
        L("    # breathing -> Z scale modulation; eye fixation -> head tilt.");
        L("    for asset in imported:");
        L("        for name in asset['objects']:");
        L("            obj = bpy.data.objects.get(name)");
        L("            if obj is None:");
        L("                continue");
        L("            if obj.type == 'ARMATURE':");
        L("                obj.rotation_euler = (");
        L("                    -CMS_SHOULDER_WEIGHT * 0.20,");
        L("                    CMS_GESTURE_HESITATION * 0.25,");
        L("                    CMS_EYE_FIXATION * 0.15,");
        L("                )");
        L("                obj.scale = (1.0, 1.0, 1.0 + CMS_BREATHING_DEPTH * 0.05)");
        L("");
        L("def place_characters(imported):");
        L("    # Deterministic two-up hero blocking: hero stage-left,");
        L("    # antagonist stage-right, environment at origin.");
        L("    positions = {");
        L("        '" + T7DefaultPilotStoryBinding.HeroBlockingHint        + "':     (-1.4, 0.0, 0.0),");
        L("        '" + T7DefaultPilotStoryBinding.AntagonistBlockingHint  + "':      ( 1.4, 0.0, 0.0),");
        L("        '" + T7DefaultPilotStoryBinding.EnvironmentBlockingHint + "': (0.0, 0.0, 0.0),");
        L("    }");
        L("    for asset in imported:");
        L("        loc = positions.get(asset['kind'], (0.0, 0.0, 0.0))");
        L("        for name in asset['objects']:");
        L("            obj = bpy.data.objects.get(name)");
        L("            if obj is None or obj.parent is not None:");
        L("                continue");
        L("            sway = math.sin(CMS_BALANCE_INSTABILITY * math.pi) * 0.02");
        L("            obj.location = (loc[0] + sway, loc[1], loc[2])");
        L("");
        L("def build_three_point_lighting():");
        L("    # Key (warm, stage-right), Fill (cool, stage-left), Rim (back).");
        L("    bpy.ops.object.light_add(type='AREA', location=( 3.0, -2.5, 3.0))");
        L("    key = bpy.context.object");
        L("    key.name = 'key_light'");
        L("    key.data.energy = 600.0 + 400.0 * ERM_LIGHTING_DIFFUSION");
        L("    key.data.size = 1.5");
        L("    key.data.color = (1.00, 0.92, 0.78)");
        L("    bpy.ops.object.light_add(type='AREA', location=(-3.0, -2.0, 2.5))");
        L("    fill = bpy.context.object");
        L("    fill.name = 'fill_light'");
        L("    fill.data.energy = 200.0 + 200.0 * (1.0 - ERM_SHADOW_STABILITY)");
        L("    fill.data.size = 2.0");
        L("    fill.data.color = (0.78, 0.86, 1.00)");
        L("    bpy.ops.object.light_add(type='AREA', location=( 0.0, 3.5, 3.5))");
        L("    rim = bpy.context.object");
        L("    rim.name = 'rim_light'");
        L("    rim.data.energy = 350.0 + 250.0 * ERM_COLOR_BREATHING");
        L("    rim.data.size = 1.0");
        L("    rim.data.color = (1.00, 0.80, 0.60)");
        L("");
        L("def place_cinematic_camera():");
        L("    bpy.ops.object.camera_add(location=(0.0, -7.0, 1.6), rotation=(math.radians(85.0), 0.0, 0.0))");
        L("    cam = bpy.context.object");
        L("    cam.name = 'cinematic_camera'");
        L("    cam.data.lens = 50.0");
        L("    cam.data.sensor_width = 36.0");
        L("    cam.data.dof.use_dof = True");
        L("    cam.data.dof.focus_distance = 7.0");
        L("    cam.data.dof.aperture_fstop = 2.8 + 1.5 * ERM_DEPTH_FALLOFF");
        L("    bpy.context.scene.camera = cam");
        L("");
        L("def configure_eevee_next():");
        L("    scene = bpy.context.scene");
        L("    scene.render.engine = 'BLENDER_EEVEE_NEXT'");
        L("    scene.render.image_settings.file_format = 'PNG'");
        L("    scene.render.resolution_x = RESOLUTION_X");
        L("    scene.render.resolution_y = RESOLUTION_Y");
        L("    scene.render.resolution_percentage = 100");
        L("    eevee = scene.eevee");
        L("    if hasattr(eevee, 'taa_render_samples'):");
        L("        eevee.taa_render_samples = max(1, int(round(16 + 48 * ERM_LIGHTING_DIFFUSION)))");
        L("    if hasattr(eevee, 'shadow_cube_size'):");
        L("        eevee.shadow_cube_size = str(int(round(128 * (2 ** int(round(4 * ERM_SHADOW_STABILITY))))))");
        L("    scene.view_settings.exposure = (ERM_COLOR_BREATHING - 0.5) * 2.0");
        L("    scene.view_settings.gamma = 1.0 + (ERM_DEPTH_FALLOFF - 0.5) * 0.4");
        L("");
        L("def render_beat(out_dir):");
        L("    bpy.context.scene.render.filepath = out_dir + '/frame_'");
        L("    bpy.ops.render.render(animation=True)");
        L("");
        L("def main(asset_root, out_dir):");
        L("    reset_scene()");
        L("    imported = import_bundle(asset_root)");
        L("    place_characters(imported)");
        L("    apply_cms_pose(imported)");
        L("    build_three_point_lighting()");
        L("    place_cinematic_camera()");
        L("    configure_eevee_next()");
        L("    render_beat(out_dir)");
        L("");
        L("if __name__ == '__main__':");
        L("    import sys");
        L("    args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []");
        L("    asset_root = args[0] if len(args) >= 1 else '.'");
        L("    out_dir = args[1] if len(args) >= 2 else '.'");
        L("    main(asset_root, out_dir)");
        return sb.ToString();
    }

    private static string F(double v) => v.ToString("F6", CultureInfo.InvariantCulture);

    private static string Quote(string s)
    {
        var escaped = s.Replace("\\", "\\\\").Replace("'", "\\'");
        return "'" + escaped + "'";
    }

    private static byte[] CanonicalJson(CinematicSceneBpyScriptReceipt r)
    {
        var stripped = r with { ScriptHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
            Converters = { new JsonStringEnumConverter() },
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static CinematicSceneBpyScriptReceipt Sign(
        CinematicSceneBpyScriptReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
    {
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        var msg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        var sig = RsaModularSign.Sign(msg, d, n);
        return r with
        {
            ScriptHashBlake2b = Convert.ToHexString(hash.Digest),
            SignatureHex = sig.ToString("X", CultureInfo.InvariantCulture),
        };
    }

    public static bool Verify(CinematicSceneBpyScriptReceipt r, BigInteger eExp, BigInteger n)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (string.IsNullOrEmpty(r.ScriptHashBlake2b)) return false;
        if (string.IsNullOrEmpty(r.SignatureHex)) return false;
        var bytes = CanonicalJson(r);
        var hash = Blake2bHash.Hash(bytes, 32);
        if (!string.Equals(Convert.ToHexString(hash.Digest), r.ScriptHashBlake2b, StringComparison.OrdinalIgnoreCase))
            return false;
        var expectedMsg = new BigInteger(hash.Digest, isUnsigned: true, isBigEndian: true) % n;
        if (!BigInteger.TryParse("0" + r.SignatureHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var sig))
            return false;
        return BigInteger.ModPow(sig, eExp, n) == expectedMsg;
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
