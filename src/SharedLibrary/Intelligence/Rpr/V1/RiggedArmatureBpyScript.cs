// Bharat Cinema OS - Epic I1 - RiggedArmatureBpyScript generator.
// Retires the bpy-script half of D9 (no real frame surface).
// Pure-static. Reads signed CmsRigCurveReceipt (G1) + signed
// ErmRenderReceipt (G5a) for the same beat, emits a deterministic
// Blender Python script that builds a single rigged armature,
// animates five biomechanics axes, configures EEVEE-Next with
// the four ERM renderer biases, and renders one frame per beat
// frame to a caller-supplied output path placeholder. Script is
// signed under "cinema.rpr.bpy". The I2 EeveeNextRunner consumes
// this receipt as its single source of truth.
//
// Determinism contract:
//   - Script source is a pure function of (cms axes, erm axes,
//     FramesPerBeat). No timestamps, no GUIDs, no environment.
//   - Numeric formatting uses InvariantCulture "F6" so the
//     scriptHash is byte-stable across machines.
//
// Cross-binding contract:
//   - cms.BeatId == erm.BeatId (else namespaced throw)
//   - cms.SourceTensorHashBlake2b == erm.SourceTensorHashBlake2b
//     (else namespaced throw)
//   - both must be signed.

using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharedLibrary.Intelligence.Cms.V1;
using SharedLibrary.Intelligence.Erm.V1;
using SharedLibrary.Intelligence.VideoLab;

namespace SharedLibrary.Intelligence.Rpr.V1;

public static class RiggedArmatureBpyScript
{
    public const string Ns = "cinema.rpr.bpy";
    public const int MinFramesPerBeat = 1;
    public const int MaxFramesPerBeat = 240;

    public static RiggedArmatureBpyScriptReceipt Generate(
        CmsRigCurveReceipt cms,
        ErmRenderReceipt erm,
        int framesPerBeat)
    {
        ArgumentNullException.ThrowIfNull(cms);
        ArgumentNullException.ThrowIfNull(erm);

        if (string.IsNullOrEmpty(cms.CurveHashBlake2b) || string.IsNullOrEmpty(cms.SignatureHex))
            throw new InvalidOperationException(Reason("cms-unsigned"));
        if (string.IsNullOrEmpty(erm.RenderHashBlake2b) || string.IsNullOrEmpty(erm.SignatureHex))
            throw new InvalidOperationException(Reason("erm-unsigned"));
        if (string.IsNullOrWhiteSpace(cms.BeatId))
            throw new InvalidOperationException(Reason("cms-beat-id-empty"));
        if (string.IsNullOrWhiteSpace(cms.EmbodimentId))
            throw new InvalidOperationException(Reason("cms-embodiment-id-empty"));
        if (!string.Equals(cms.BeatId, erm.BeatId, StringComparison.Ordinal))
            throw new InvalidOperationException(Reason("beat-id-mismatch"));
        if (!string.Equals(cms.SourceTensorHashBlake2b, erm.SourceTensorHashBlake2b, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Reason("source-tensor-hash-mismatch"));
        if (framesPerBeat < MinFramesPerBeat || framesPerBeat > MaxFramesPerBeat)
            throw new InvalidOperationException(Reason($"frames-per-beat-out-of-range|frames={framesPerBeat}|min={MinFramesPerBeat}|max={MaxFramesPerBeat}"));

        var source = EmitScript(cms, erm, framesPerBeat);

        return new RiggedArmatureBpyScriptReceipt(
            Schema: RiggedArmatureBpyScriptReceipt.SchemaTag,
            BeatId: cms.BeatId,
            EmbodimentId: cms.EmbodimentId,
            StoryAxisTag: erm.StoryAxisTag,
            NativityAxisTag: erm.NativityAxisTag,
            FramesPerBeat: framesPerBeat,
            ScriptSource: source,
            SourceCurveHashBlake2b: cms.CurveHashBlake2b,
            SourceRenderHashBlake2b: erm.RenderHashBlake2b,
            ScriptHashBlake2b: "",
            SignatureHex: "");
    }

    private static string EmitScript(CmsRigCurveReceipt cms, ErmRenderReceipt erm, int framesPerBeat)
    {
        // Bharat I1 deterministic bpy script. Consumed by I2
        // EeveeNextRunner under RUN_REAL_RENDER=1. Pure function
        // of the signed receipts above; no clock, no GUIDs.
        var sb = new StringBuilder(2048);
        void L(string s) => sb.Append(s).Append('\n');

        L("# Bharat Cinema OS - I1 deterministic bpy script");
        L("# Ns: " + Ns);
        L("# BeatId: " + cms.BeatId);
        L("# EmbodimentId: " + cms.EmbodimentId);
        L("# StoryAxis: " + erm.StoryAxisTag);
        L("# NativityAxis: " + erm.NativityAxisTag);
        L("# SourceCurveHash: " + cms.CurveHashBlake2b);
        L("# SourceRenderHash: " + erm.RenderHashBlake2b);
        L("import bpy");
        L("import math");
        L("");
        L("BEAT_ID = " + Quote(cms.BeatId));
        L("EMBODIMENT_ID = " + Quote(cms.EmbodimentId));
        L("FRAMES_PER_BEAT = " + framesPerBeat.ToString(CultureInfo.InvariantCulture));
        L("");
        L("# CMS biomechanics axes (G1)");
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
        L("def reset_scene():");
        L("    bpy.ops.wm.read_factory_settings(use_empty=True)");
        L("    bpy.context.scene.frame_start = 1");
        L("    bpy.context.scene.frame_end = FRAMES_PER_BEAT");
        L("");
        L("def build_armature():");
        L("    bpy.ops.object.armature_add(enter_editmode=False, location=(0.0, 0.0, 0.0))");
        L("    arm = bpy.context.object");
        L("    arm.name = EMBODIMENT_ID");
        L("    return arm");
        L("");
        L("def animate_armature(arm):");
        L("    for f in range(1, FRAMES_PER_BEAT + 1):");
        L("        bpy.context.scene.frame_set(f)");
        L("        t = (f - 1) / max(1, FRAMES_PER_BEAT - 1)");
        L("        sway = math.sin(t * math.pi) * CMS_BALANCE_INSTABILITY");
        L("        breath = math.sin(t * 2.0 * math.pi) * CMS_BREATHING_DEPTH");
        L("        arm.location = (sway, 0.0, breath)");
        L("        arm.rotation_euler = (");
        L("            CMS_SHOULDER_WEIGHT * 0.25,");
        L("            CMS_GESTURE_HESITATION * 0.25,");
        L("            CMS_EYE_FIXATION * 0.25,");
        L("        )");
        L("        arm.keyframe_insert(data_path='location', frame=f)");
        L("        arm.keyframe_insert(data_path='rotation_euler', frame=f)");
        L("");
        L("def configure_eevee_next():");
        L("    scene = bpy.context.scene");
        L("    scene.render.engine = 'BLENDER_EEVEE_NEXT'");
        L("    scene.render.image_settings.file_format = 'PNG'");
        L("    scene.render.resolution_x = 256");
        L("    scene.render.resolution_y = 256");
        L("    scene.render.resolution_percentage = 100");
        L("    eevee = scene.eevee");
        L("    # ERM bias mapping (deterministic; values are already clamped [0,1])");
        L("    if hasattr(eevee, 'taa_render_samples'):");
        L("        eevee.taa_render_samples = max(1, int(round(8 + 24 * ERM_LIGHTING_DIFFUSION)))");
        L("    if hasattr(eevee, 'shadow_cube_size'):");
        L("        # 7..11 => 128..2048");
        L("        eevee.shadow_cube_size = str(int(round(128 * (2 ** int(round(4 * ERM_SHADOW_STABILITY))))))");
        L("    scene.view_settings.exposure = (ERM_COLOR_BREATHING - 0.5) * 2.0");
        L("    scene.view_settings.gamma = 1.0 + (ERM_DEPTH_FALLOFF - 0.5) * 0.4");
        L("");
        L("def render_beat(out_dir):");
        L("    bpy.context.scene.render.filepath = out_dir + '/frame_'");
        L("    bpy.ops.render.render(animation=True)");
        L("");
        L("def main(out_dir):");
        L("    reset_scene()");
        L("    arm = build_armature()");
        L("    animate_armature(arm)");
        L("    configure_eevee_next()");
        L("    render_beat(out_dir)");
        L("");
        L("if __name__ == '__main__':");
        L("    import sys");
        L("    args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []");
        L("    out_dir = args[0] if args else '.'");
        L("    main(out_dir)");
        return sb.ToString();
    }

    private static string F(double v) => v.ToString("F6", CultureInfo.InvariantCulture);

    private static string Quote(string s)
    {
        // Deterministic single-quoted Python literal; rig-receipt
        // string fields cannot legally contain raw single quotes
        // or backslashes (signer would have rejected them upstream),
        // so a simple replace-then-quote is enough.
        var escaped = s.Replace("\\", "\\\\").Replace("'", "\\'");
        return "'" + escaped + "'";
    }

    private static byte[] CanonicalJson(RiggedArmatureBpyScriptReceipt r)
    {
        var stripped = r with { ScriptHashBlake2b = "", SignatureHex = "" };
        var opts = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = null,
            DictionaryKeyPolicy = null,
            NumberHandling = JsonNumberHandling.Strict,
        };
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = false }))
            JsonSerializer.Serialize(w, stripped, opts);
        return ms.ToArray();
    }

    public static RiggedArmatureBpyScriptReceipt Sign(
        RiggedArmatureBpyScriptReceipt r, BigInteger d, BigInteger eExp, BigInteger n)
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

    public static bool Verify(RiggedArmatureBpyScriptReceipt r, BigInteger eExp, BigInteger n)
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
