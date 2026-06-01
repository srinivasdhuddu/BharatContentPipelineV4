// Bharat Cinema OS - Phase E6.2 - F25 Child-Imagination interpreter.
//
// Play-grammar recipes: bright pastel/candy palette, oversized
// "toy-like" feel via scaled dust + Workbench matcap render.
// Pink character, mint ground, lavender hills, lemon dust.
// Sky is dreamy pastel rose.
//
// Reuses F1 emitter output and patches render settings.
//
// Reason-trace Ns = "rcos.pinterp.f25.child.v1".

namespace SharedLibrary.Intelligence.Pinterp.V1;

using System.Collections.Generic;
using System.Globalization;
using System.Text;
using SharedLibrary.Intelligence.Pae.V1;
using SharedLibrary.Intelligence.Penv.V1;
using SharedLibrary.Intelligence.Pperf.V1;

public static class F25ChildImaginationMp4Emitter
{
    public const string Ns = "rcos.pinterp.f25.child.v1";
    public const string ScriptSchema = "rcos.pinterp.f25.child.v1";
    public const string FormatTag = "F25";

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
        var f1 = F1FullThreeDMp4Emitter.Emit(
            cp, characterSeed, ep, envSeed, walk, camera,
            blendPath, pngSequenceDir, resW, resH, frameStart, frameEnd, fps);

        var marker = "# === F1 PNG-sequence render settings";
        var idx = f1.IndexOf(marker, System.StringComparison.Ordinal);
        var head = idx >= 0 ? f1.Substring(0, idx) : f1;

        var sb = new StringBuilder(head.Length + 2048);
        sb.Append(head);
        sb.AppendLine("# === F25 Child-Imagination PNG-sequence render settings (E6.2 interpreter) ===");
        sb.AppendLine("def _mk_mat(name, rgb):");
        sb.AppendLine("    m = bpy.data.materials.new(name)");
        sb.AppendLine("    m.diffuse_color = (rgb[0], rgb[1], rgb[2], 1.0)");
        sb.AppendLine("    m.specular_intensity = 0.05");
        sb.AppendLine("    m.roughness = 0.95");
        sb.AppendLine("    return m");
        sb.AppendLine("_mat_char  = _mk_mat('ChildCharacter', (0.98, 0.55, 0.80))   # bubblegum pink");
        sb.AppendLine("_mat_ground = _mk_mat('ChildGround', (0.65, 0.95, 0.70))     # mint candy");
        sb.AppendLine("_mat_hill  = _mk_mat('ChildHill',  (0.80, 0.75, 1.00))       # lavender");
        sb.AppendLine("_mat_dust  = _mk_mat('ChildDust',  (1.00, 0.96, 0.55))       # lemon sherbet");
        sb.AppendLine("for ob in bpy.data.objects:");
        sb.AppendLine("    if ob.type != 'MESH': continue");
        sb.AppendLine("    nm = ob.name");
        sb.AppendLine("    if nm.startswith('Humanoid'):     ob.data.materials.append(_mat_char)");
        sb.AppendLine("    elif nm == 'Ground':              ob.data.materials.append(_mat_ground)");
        sb.AppendLine("    elif nm.startswith('Hill_'):      ob.data.materials.append(_mat_hill)");
        sb.AppendLine("    elif nm.startswith('Dust_'):      ob.data.materials.append(_mat_dust)");
        sb.AppendLine();
        sb.AppendLine("scn = bpy.context.scene");
        sb.AppendLine("scn.render.engine = 'BLENDER_WORKBENCH'");
        sb.AppendLine("try:");
        sb.AppendLine("    scn.display.shading.light = 'MATCAP'");
        sb.AppendLine("    scn.display.shading.color_type = 'MATERIAL'");
        sb.AppendLine("    scn.display.shading.show_cavity = False");
        sb.AppendLine("except Exception: pass");
        sb.AppendLine("scn.render.resolution_x = " + resW.ToString(inv));
        sb.AppendLine("scn.render.resolution_y = " + resH.ToString(inv));
        sb.AppendLine("scn.render.resolution_percentage = 100");
        sb.AppendLine("scn.render.fps = " + fps.ToString(inv));
        sb.AppendLine("scn.frame_start = " + frameStart.ToString(inv));
        sb.AppendLine("scn.frame_end   = " + frameEnd.ToString(inv));
        sb.AppendLine("scn.render.image_settings.file_format = 'PNG'");
        sb.AppendLine("scn.render.image_settings.color_mode = 'RGB'");
        sb.AppendLine("scn.render.image_settings.color_depth = '8'");
        sb.AppendLine("scn.render.filepath = " + PyStr(pngSequenceDir + "/frame_"));
        sb.AppendLine("# Dreamy pastel-rose sky.");
        sb.AppendLine("_w = bpy.data.worlds.get('World')");
        sb.AppendLine("if _w and _w.use_nodes:");
        sb.AppendLine("    _bg = _w.node_tree.nodes.get('Background')");
        sb.AppendLine("    if _bg is not None: _bg.inputs[0].default_value = (1.00, 0.85, 0.92, 1.0)");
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
