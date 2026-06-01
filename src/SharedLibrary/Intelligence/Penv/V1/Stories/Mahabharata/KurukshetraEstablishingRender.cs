// Bharat Cinema OS - Phase E2.4 - Kurukshetra render emitter (V3 visual gate).   // FORBIDDEN-LITERAL-ALLOWED: file-header naming the Phase-E2.4 emitter surface.
//
// Extends BattlefieldBpyEmitter with cinematic camera + sun light
// + sky-blue world background + Eevee Next render settings.
//
// Camera: wide establishing shot, 28mm lens, low-eye-height (1.6m)
// pointed slightly downward toward the far horizon ring.
//
// Reason-trace Ns = "rcos.penv.kurukshetra.render.v1".

namespace SharedLibrary.Intelligence.Penv.V1;

using System.Globalization;
using System.Text;

public static class KurukshetraEstablishingRender
{
    public const string Ns = "rcos.penv.kurukshetra.render.v1";
    public const string ScriptSchema = "rcos.penv.kurukshetra.render.v1";

    public static string Emit(
        BattlefieldProportions p,
        long seed,
        string blendPath,
        string pngPath,
        int resW = 1024,
        int resH = 576)
    {
        var inv = CultureInfo.InvariantCulture;
        string F(double v) => v.ToString("R", inv);

        var baseScript = BattlefieldBpyEmitter.Emit(p, seed, blendPath);
        var saveMarker = "# --- Save ---";
        var idx = baseScript.IndexOf(saveMarker, System.StringComparison.Ordinal);
        var head = idx >= 0 ? baseScript.Substring(0, idx) : baseScript;

        var sb = new StringBuilder(head.Length + 2048);
        sb.Append(head);
        sb.AppendLine("# --- Camera + sun + render (V3 establishing) ---");
        sb.AppendLine("# Hide the inverted sky dome - world-blue background handles sky.");
        sb.AppendLine("if 'SkyDome' in bpy.data.objects:");
        sb.AppendLine("    bpy.data.objects['SkyDome'].hide_render = True");
        sb.AppendLine("cam_data = bpy.data.cameras.new('PenvCam')");
        sb.AppendLine("cam_data.lens = 35.0  # 35mm cinematic establishing");
        sb.AppendLine("cam = bpy.data.objects.new('PenvCam', cam_data)");
        sb.AppendLine("bpy.context.collection.objects.link(cam)");
        // Elevated camera outside ground, inside dome; tilted down toward origin/hill ring.
        sb.AppendLine("cam.location = (0.0, " + F(-p.GroundRadiusMeters * 1.4) + ", " + F(p.HorizonRingHeight * 1.6) + ")");
        sb.AppendLine("cam.rotation_euler = (1.2566, 0.0, 0.0)  # 72deg from -Z, looking down-forward");
        sb.AppendLine("bpy.context.scene.camera = cam");
        sb.AppendLine();
        sb.AppendLine("# Sun light");
        sb.AppendLine("sun_data = bpy.data.lights.new('PenvSun', type='SUN')");
        sb.AppendLine("sun_data.energy = 4.0");
        sb.AppendLine("sun = bpy.data.objects.new('PenvSun', sun_data)");
        sb.AppendLine("sun.location = (40.0, -40.0, 80.0)");
        sb.AppendLine("sun.rotation_euler = (0.6, 0.0, 0.7)");
        sb.AppendLine("bpy.context.collection.objects.link(sun)");
        sb.AppendLine();
        sb.AppendLine("# Sky-blue world background");
        sb.AppendLine("world = bpy.data.worlds.get('World') or bpy.data.worlds.new('World')");
        sb.AppendLine("bpy.context.scene.world = world");
        sb.AppendLine("world.use_nodes = True");
        sb.AppendLine("bg = world.node_tree.nodes.get('Background')");
        sb.AppendLine("if bg is not None: bg.inputs[0].default_value = (0.42, 0.55, 0.72, 1.0)");
        sb.AppendLine();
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
        sb.AppendLine();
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
