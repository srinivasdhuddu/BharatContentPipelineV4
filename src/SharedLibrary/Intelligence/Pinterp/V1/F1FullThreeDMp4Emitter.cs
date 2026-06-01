// Bharat Cinema OS - Phase E5.1 - F1 Full-3D mp4 interpreter.
//
// Extends KurukshetraSceneEmitter to render an mp4 animation
// (not single PNG). Scene frame range 1..frameCount; PNG output
// muxed by Blender's built-in FFmpeg encoder.
//
// Determinism: same (recipes, beat, seed) -> byte-identical
// script. Real mp4 byte determinism is Blender/FFmpeg-encoder
// territory and NOT claimed here (Vow 12); we sign the SCRIPT
// hash + the rendered mp4's blake2b separately on the artifact
// node.
//
// Reason-trace Ns = "rcos.pinterp.f1.mp4.v1".

namespace SharedLibrary.Intelligence.Pinterp.V1;

using System.Collections.Generic;
using System.Globalization;
using System.Text;
using SharedLibrary.Intelligence.Pae.V1;
using SharedLibrary.Intelligence.Penv.V1;
using SharedLibrary.Intelligence.Pperf.V1;

public static class F1FullThreeDMp4Emitter
{
    public const string Ns = "rcos.pinterp.f1.mp4.v1";
    public const string ScriptSchema = "rcos.pinterp.f1.mp4.v1";
    public const string FormatTag = "F1";

    public static string Emit(
        HumanoidProportions cp, long characterSeed,
        BattlefieldProportions ep, long envSeed,
        IReadOnlyList<WalkCycleFrame> walk,
        IReadOnlyList<CameraKeyframe> camera,
        string blendPath, string pngSequenceDir,
        int resW = 1024, int resH = 576,
        int frameStart = 1, int frameEnd = 48,
        int fps = 24)
    {
        var inv = CultureInfo.InvariantCulture;
        // Reuse single-frame scene script up to (but not including) the
        // render block, then replace render settings with PNG sequence.
        var single = KurukshetraSceneEmitter.Emit(
            cp, characterSeed, ep, envSeed, walk, camera,
            blendPath, pngSequenceDir, resW, resH, renderFrame: frameStart);
        var marker = "scn = bpy.context.scene";
        var idx = single.IndexOf(marker, System.StringComparison.Ordinal);
        var head = idx >= 0 ? single.Substring(0, idx) : single;

        var sb = new StringBuilder(head.Length + 1024);
        sb.Append(head);
        sb.AppendLine("# === F1 PNG-sequence render settings (E5.1 interpreter) ===");
        sb.AppendLine("scn = bpy.context.scene");
        sb.AppendLine("scn.render.engine = 'BLENDER_EEVEE_NEXT' if 'BLENDER_EEVEE_NEXT' in {e.identifier for e in scn.render.bl_rna.properties['engine'].enum_items} else 'BLENDER_EEVEE'");
        sb.AppendLine("scn.render.resolution_x = " + resW.ToString(inv));
        sb.AppendLine("scn.render.resolution_y = " + resH.ToString(inv));
        sb.AppendLine("scn.render.resolution_percentage = 100");
        sb.AppendLine("scn.render.fps = " + fps.ToString(inv));
        sb.AppendLine("scn.frame_start = " + frameStart.ToString(inv));
        sb.AppendLine("scn.frame_end   = " + frameEnd.ToString(inv));
        sb.AppendLine("scn.render.image_settings.file_format = 'PNG'");
        sb.AppendLine("scn.render.image_settings.color_mode = 'RGB'");
        sb.AppendLine("scn.render.image_settings.color_depth = '8'");
        // Blender appends 4-digit frame number + .png to the filepath.
        sb.AppendLine("scn.render.filepath = " + PyStr(pngSequenceDir + "/frame_"));
        sb.AppendLine("if hasattr(scn, 'eevee'):");
        sb.AppendLine("    try: scn.eevee.taa_render_samples = 8");
        sb.AppendLine("    except Exception: pass");
        sb.AppendLine("bpy.ops.render.render(animation=True)");
        sb.AppendLine();
        sb.AppendLine("bpy.ops.wm.save_as_mainfile(filepath=" + PyStr(blendPath) + ", compress=False)");
        return sb.ToString();
    }

    private static string PyStr(string s)
    {
        var sb = new StringBuilder(s.Length + 2);
        sb.Append('\'');
        foreach (var c in s)
        {
            switch (c)
            {
                case '\\': sb.Append("\\\\"); break;
                case '\'': sb.Append("\\'"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                default: sb.Append(c); break;
            }
        }
        sb.Append('\'');
        return sb.ToString();
    }
}
