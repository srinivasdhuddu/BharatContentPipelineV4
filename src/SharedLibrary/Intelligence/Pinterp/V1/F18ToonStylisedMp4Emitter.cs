// Bharat Cinema OS - Phase E5.4-ish - F18 Toon Stylised interpreter.
//
// Same PCDU recipes, comic-book vivid cel palette + cavity ink.
// Reuses F1 emitter output and patches render settings to a
// vibrant primary palette via Workbench engine.
//
// Reason-trace Ns = "rcos.pinterp.f18.toon.v1".

namespace SharedLibrary.Intelligence.Pinterp.V1;

using System.Collections.Generic;
using System.Globalization;
using System.Text;
using SharedLibrary.Intelligence.Pae.V1;
using SharedLibrary.Intelligence.Penv.V1;
using SharedLibrary.Intelligence.Pperf.V1;

public static class F18ToonStylisedMp4Emitter
{
    public const string Ns = "rcos.pinterp.f18.toon.v1";
    public const string ScriptSchema = "rcos.pinterp.f18.toon.v1";
    public const string FormatTag = "F18";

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
        sb.AppendLine("# === F18 Toon-Stylised PNG-sequence render settings ===");
        sb.AppendLine("def _mk_mat(name, rgb):");
        sb.AppendLine("    m = bpy.data.materials.new(name)");
        sb.AppendLine("    m.diffuse_color = (rgb[0], rgb[1], rgb[2], 1.0)");
        sb.AppendLine("    m.specular_intensity = 0.1");
        sb.AppendLine("    m.roughness = 0.7");
        sb.AppendLine("    return m");
        sb.AppendLine("_mat_char  = _mk_mat('ToonCharacter', (0.10, 0.45, 0.95))   # vivid primary blue");
        sb.AppendLine("_mat_ground = _mk_mat('ToonGround', (0.95, 0.78, 0.20))     # bright saffron");
        sb.AppendLine("_mat_hill  = _mk_mat('ToonHill',  (0.80, 0.20, 0.30))       # crimson hills");
        sb.AppendLine("_mat_dust  = _mk_mat('ToonDust',  (1.00, 0.95, 0.55))       # luminous dust");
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
        sb.AppendLine("    scn.display.shading.light = 'STUDIO'");
        sb.AppendLine("    scn.display.shading.color_type = 'MATERIAL'");
        sb.AppendLine("    scn.display.shading.show_cavity = True");
        sb.AppendLine("    scn.display.shading.cavity_type = 'BOTH'");
        sb.AppendLine("    scn.display.shading.curvature_ridge_factor = 1.0");
        sb.AppendLine("    scn.display.shading.curvature_valley_factor = 1.0");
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
        sb.AppendLine("# Comic-book vivid sky (cyan-cerulean).");
        sb.AppendLine("_w = bpy.data.worlds.get('World')");
        sb.AppendLine("if _w and _w.use_nodes:");
        sb.AppendLine("    _bg = _w.node_tree.nodes.get('Background')");
        sb.AppendLine("    if _bg is not None: _bg.inputs[0].default_value = (0.30, 0.65, 0.95, 1.0)");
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
