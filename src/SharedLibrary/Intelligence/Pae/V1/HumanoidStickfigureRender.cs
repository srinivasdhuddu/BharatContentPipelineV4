// Bharat Cinema OS - Phase E1.4 (V1 visual gate) - Render emitter.
//
// Extends HumanoidBmeshEmitter with camera + sun light + render
// settings so the produced Blender Python script yields BOTH the
// .blend artefact AND a single PNG render of the naked stickfigure
// mannequin. The output PNG is the V1 visible artefact.
//
// Determinism contract: same (proportions, seed, blendPath,
// pngPath, resW, resH) -> byte-identical script. No timestamps;
// invariant-culture floats; the render uses Eevee Next with
// fixed sample count.
//
// Reason-trace Ns = "rcos.pae.render.v1".

namespace SharedLibrary.Intelligence.Pae.V1;

using System.Globalization;
using System.Text;

public static class HumanoidStickfigureRender
{
    public const string Ns = "rcos.pae.render.v1";
    public const string ScriptSchema = "rcos.pae.humanoid.render.v1";

    public static string Emit(
        HumanoidProportions p,
        long seed,
        string blendPath,
        string pngPath,
        int resW = 512,
        int resH = 512)
    {
        var inv = CultureInfo.InvariantCulture;
        string F(double v) => v.ToString("R", inv);

        // Start with the base bmesh script (which already saves
        // a .blend); strip its trailing save line and append
        // camera + light + render + save.
        var baseScript = HumanoidBmeshEmitter.Emit(p, seed, blendPath);
        // Remove the trailing "bpy.ops.wm.save_as_mainfile(...)" line
        // so we can append render block then re-save.
        var saveMarker = "# --- Save ---";
        var idx = baseScript.IndexOf(saveMarker, System.StringComparison.Ordinal);
        var head = idx >= 0 ? baseScript.Substring(0, idx) : baseScript;

        var sb = new StringBuilder(head.Length + 2048);
        sb.Append(head);
        sb.AppendLine("# --- Camera + light + render (V1.1 hero framing) ---");
        sb.AppendLine("cam_data = bpy.data.cameras.new('PaeCam')");
        sb.AppendLine("cam_data.lens = 50.0  # 50mm normal-portrait");
        sb.AppendLine("cam = bpy.data.objects.new('PaeCam', cam_data)");
        sb.AppendLine("bpy.context.collection.objects.link(cam)");
        // Frame character center between feet (z=0) and head top.
        // 50mm lens at 5.0m back fits 1.78m subject with headroom+footroom.
        var totalHeight = p.LegLengthMeters + p.TorsoLengthMeters + p.NeckLengthMeters + p.HeadHeightMeters;
        var targetZ = totalHeight * 0.5;
        sb.AppendLine("# Standard front view: cam at -Y, looking +Y, world up +Z.");
        sb.AppendLine("cam.location = (0.0, -5.0, " + F(targetZ) + ")");
        sb.AppendLine("cam.rotation_euler = (1.5707963267948966, 0.0, 0.0)");
        sb.AppendLine("bpy.context.scene.camera = cam");
        sb.AppendLine("sun_data = bpy.data.lights.new('PaeSun', type='SUN')");
        sb.AppendLine("sun_data.energy = 3.0");
        sb.AppendLine("sun = bpy.data.objects.new('PaeSun', sun_data)");
        sb.AppendLine("sun.location = (4.0, -4.0, 6.0)");
        sb.AppendLine("sun.rotation_euler = (0.7853981633974483, 0.0, 0.7853981633974483)");
        sb.AppendLine("bpy.context.collection.objects.link(sun)");
        sb.AppendLine("scn = bpy.context.scene");
        sb.AppendLine("scn.render.engine = 'BLENDER_EEVEE_NEXT' if 'BLENDER_EEVEE_NEXT' in {e.identifier for e in scn.render.bl_rna.properties['engine'].enum_items} else 'BLENDER_EEVEE'");
        sb.AppendLine("scn.render.resolution_x = " + resW.ToString(inv));
        sb.AppendLine("scn.render.resolution_y = " + resH.ToString(inv));
        sb.AppendLine("scn.render.resolution_percentage = 100");
        sb.AppendLine("scn.render.image_settings.file_format = 'PNG'");
        sb.AppendLine("scn.render.image_settings.color_mode = 'RGB'");
        sb.AppendLine("scn.render.image_settings.color_depth = '8'");
        sb.AppendLine("scn.render.filepath = " + PyStr(pngPath));
        sb.AppendLine("if hasattr(scn, 'eevee'):");
        sb.AppendLine("    try: scn.eevee.taa_render_samples = 16");
        sb.AppendLine("    except Exception: pass");
        sb.AppendLine("# Mid-grey world background for stickfigure visibility");
        sb.AppendLine("world = bpy.data.worlds.get('World') or bpy.data.worlds.new('World')");
        sb.AppendLine("scn.world = world");
        sb.AppendLine("world.use_nodes = True");
        sb.AppendLine("bg = world.node_tree.nodes.get('Background')");
        sb.AppendLine("if bg is not None: bg.inputs[0].default_value = (0.18, 0.18, 0.20, 1.0)");
        sb.AppendLine();
        sb.AppendLine("# --- Render single still ---");
        sb.AppendLine("bpy.ops.render.render(write_still=True)");
        sb.AppendLine();
        sb.AppendLine("# --- Save .blend ---");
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
