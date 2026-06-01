// Bharat Cinema OS - Phase D7 - Procedural shader VFX nodegroup emitter.
//
// Consumes a SIGNED ShaderVfxPatchSpec and emits a deterministic
// Blender 4.5+ Python script that constructs a procedural Eevee-Next
// shader nodegroup (material node-tree) per kind:
//
//   - Aura     : Fresnel → ColorRamp → Emission (rim-light halo).
//   - Caustics : TexCoord → WaveTexture → ColorRamp → Emission
//                (refractive light pattern).
//   - Glow     : LayerWeight → ColorRamp → Emission (soft bloom shell).
//   - Smoke    : TexCoord → NoiseTexture → ColorRamp → Principled
//                Volume (volumetric scatter).
//
// The shader is attached to a host icosphere as the active material;
// brother renders one frame under Eevee Next (BCP_OUTPUT_FRAME-aware,
// mirroring the D4/D6 harness pattern).
//
// The emitter REFUSES at the door if the spec's RSA signature does
// not verify against the supplied charter (eExp, n). Bytes returned
// are UTF-8 of the script; the host runner can Blake2b-hash these
// bytes into a downstream RenderedArtifact (mirrors the D4/D6 chain).
//
// Honest scope: D7 ships the shader-graph builder + render harness.
// Real Blender execution lands when brother runs `blender
// --background --python` on the emitted script (small wiring follow-up
// of `PhaseDRealBlenderE2ELiveTests`).
//
// Reason-trace Ns = "rcos.pae.shader.vfx".

namespace SharedLibrary.Intelligence.Pae.V1;

using System;
using System.Globalization;
using System.Numerics;
using System.Text;

public static class ShaderVfxNodegroupEmitter
{
    public const string Ns         = "rcos.pae.shader.vfx";
    public const string ScriptTag  = "rcos.pae.shader.vfx.v1";
    public const int    DefaultFps = 24;

    public static byte[] Emit(
        ShaderVfxPatchSpec spec,
        string blendPath,
        string pngPath,
        BigInteger eExp,
        BigInteger n,
        int resW = 512,
        int resH = 512,
        int fps  = DefaultFps)
    {
        if (spec is null) throw new ArgumentNullException(nameof(spec));
        if (string.IsNullOrWhiteSpace(blendPath)) throw new InvalidOperationException($"{Ns}|blend-path-empty");
        if (string.IsNullOrWhiteSpace(pngPath))   throw new InvalidOperationException($"{Ns}|png-path-empty");
        if (resW <= 0 || resH <= 0)               throw new InvalidOperationException($"{Ns}|resolution-non-positive|{resW}x{resH}");
        if (fps <= 0 || fps > 240)                throw new InvalidOperationException($"{Ns}|fps-out-of-range|{fps}");

        if (!ShaderVfxPatchSpecAssembler.Verify(spec, eExp, n))
            throw new InvalidOperationException($"{Ns}|spec-signature-invalid|{spec.Kind}");

        var inv = CultureInfo.InvariantCulture;
        string F(double v) => v.ToString("R", inv);

        // Hue → HSV-derived RGB (deterministic, fully inline).
        var (r, g, b) = HueToRgb(spec.HueDegrees);

        var sb = new StringBuilder(4096);

        sb.Append("# Bharat Cinema OS - Phase D7 - Procedural shader VFX render script.\n");
        sb.Append("# Ns: ").Append(Ns).Append('\n');
        sb.Append("# ScriptTag: ").Append(ScriptTag).Append('\n');
        sb.Append("# SpecSchema: ").Append(spec.Schema).Append('\n');
        sb.Append("# Kind: ").Append(spec.Kind).Append('\n');
        sb.Append("# IntensityScalar: ").Append(F(spec.IntensityScalar)).Append('\n');
        sb.Append("# HueDegrees: ").Append(F(spec.HueDegrees)).Append('\n');
        sb.Append("# Seed: ").Append(spec.Seed.ToString(inv)).Append('\n');
        sb.Append("# SpecHashBlake2b: ").Append(spec.SpecHashBlake2b).Append('\n');
        sb.Append("# SignatureHex: ").Append(spec.SignatureHex).Append('\n');
        sb.Append("# Fps: ").Append(fps.ToString(inv)).Append('\n');

        sb.Append("import bpy, os\n");
        sb.Append("for o in list(bpy.data.objects):    bpy.data.objects.remove(o, do_unlink=True)\n");
        sb.Append("for m in list(bpy.data.materials):\n");
        sb.Append("    if m.name.startswith('BCP_VFX_'): bpy.data.materials.remove(m)\n");

        // ─── host object: icosphere ───────────────────────────────
        sb.Append("bpy.ops.mesh.primitive_ico_sphere_add(radius=1.0, subdivisions=3, location=(0.0, 0.0, 0.0))\n");
        sb.Append("host = bpy.context.active_object\n");
        sb.Append("host.name = 'VfxHost'\n");

        // ─── material with use_nodes ──────────────────────────────
        sb.Append("mat = bpy.data.materials.new(name='BCP_VFX_").Append(spec.Kind).Append("')\n");
        sb.Append("mat.use_nodes = True\n");
        sb.Append("nt = mat.node_tree\n");
        sb.Append("nodes = nt.nodes\n");
        sb.Append("links = nt.links\n");
        sb.Append("for n in list(nodes): nodes.remove(n)\n");
        sb.Append("out = nodes.new('ShaderNodeOutputMaterial')\n");
        sb.Append("out.location = (600, 0)\n");

        // Frozen hue → RGB on host side; emitted as a Combine RGB node
        // so the dependency graph evaluates deterministically each
        // frame.
        sb.Append("hue_rgb = nodes.new('ShaderNodeCombineRGB')\n");
        sb.Append("hue_rgb.location = (-300, -200)\n");
        sb.Append("hue_rgb.inputs['R'].default_value = ").Append(F(r)).Append('\n');
        sb.Append("hue_rgb.inputs['G'].default_value = ").Append(F(g)).Append('\n');
        sb.Append("hue_rgb.inputs['B'].default_value = ").Append(F(b)).Append('\n');

        // Frozen intensity scalar.
        sb.Append("intensity = nodes.new('ShaderNodeValue')\n");
        sb.Append("intensity.location = (-300, -400)\n");
        sb.Append("intensity.outputs[0].default_value = ").Append(F(spec.IntensityScalar)).Append('\n');

        switch (spec.Kind)
        {
            case "Aura":
                AppendAuraGraph(sb);
                break;
            case "Caustics":
                AppendCausticsGraph(sb);
                break;
            case "Glow":
                AppendGlowGraph(sb);
                break;
            case "Smoke":
                AppendSmokeGraph(sb);
                break;
            default:
                throw new InvalidOperationException($"{Ns}|unknown-kind|{spec.Kind}");
        }

        // Apply material to host.
        sb.Append("host.data.materials.append(mat)\n");

        // Camera + sun (mirrors D4 / D6 stationary harness).
        sb.Append("bpy.ops.object.camera_add(location=(0.0, -4.0, 1.5), rotation=(1.1, 0.0, 0.0))\n");
        sb.Append("cam = bpy.context.active_object\n");
        sb.Append("bpy.context.scene.camera = cam\n");
        sb.Append("bpy.ops.object.light_add(type='SUN', location=(0.0, 0.0, 10.0))\n");

        // Eevee Next render config.
        sb.Append("scn = bpy.context.scene\n");
        sb.Append("scn.render.engine = 'BLENDER_EEVEE_NEXT'\n");
        sb.Append("scn.render.resolution_x = ").Append(resW.ToString(inv)).Append('\n');
        sb.Append("scn.render.resolution_y = ").Append(resH.ToString(inv)).Append('\n');
        sb.Append("scn.render.fps = ").Append(fps.ToString(inv)).Append('\n');
        sb.Append("scn.render.image_settings.file_format = 'PNG'\n");
        sb.Append("scn.render.filepath = ").Append(PyStr(pngPath)).Append('\n');
        sb.Append("frame_override = int(os.environ.get('BCP_OUTPUT_FRAME', '1'))\n");
        sb.Append("scn.frame_set(frame_override)\n");
        sb.Append("bpy.ops.render.render(write_still=True)\n");
        sb.Append("bpy.ops.wm.save_as_mainfile(filepath=").Append(PyStr(blendPath)).Append(")\n");

        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    // ─── frozen shader-graph topologies ───────────────────────────
    private static void AppendAuraGraph(StringBuilder sb)
    {
        // Fresnel → ColorRamp → Emission → Output (rim-light halo).
        sb.Append("fres = nodes.new('ShaderNodeFresnel')\n");
        sb.Append("fres.location = (-300, 200)\n");
        sb.Append("fres.inputs['IOR'].default_value = 1.45\n");
        sb.Append("ramp = nodes.new('ShaderNodeValToRGB')\n");
        sb.Append("ramp.location = (-100, 200)\n");
        sb.Append("ramp.color_ramp.elements[0].position = 0.2\n");
        sb.Append("ramp.color_ramp.elements[1].position = 0.9\n");
        sb.Append("links.new(fres.outputs['Fac'], ramp.inputs['Fac'])\n");
        sb.Append("mix = nodes.new('ShaderNodeMixRGB')\n");
        sb.Append("mix.location = (100, 100)\n");
        sb.Append("mix.blend_type = 'MULTIPLY'\n");
        sb.Append("mix.inputs['Fac'].default_value = 1.0\n");
        sb.Append("links.new(ramp.outputs['Color'],    mix.inputs['Color1'])\n");
        sb.Append("links.new(hue_rgb.outputs['Image'], mix.inputs['Color2'])\n");
        sb.Append("emit = nodes.new('ShaderNodeEmission')\n");
        sb.Append("emit.location = (300, 100)\n");
        sb.Append("links.new(mix.outputs['Color'],     emit.inputs['Color'])\n");
        sb.Append("links.new(intensity.outputs[0],     emit.inputs['Strength'])\n");
        sb.Append("links.new(emit.outputs['Emission'], out.inputs['Surface'])\n");
    }

    private static void AppendCausticsGraph(StringBuilder sb)
    {
        // TexCoord → WaveTexture → ColorRamp → Emission (refractive pattern).
        sb.Append("texco = nodes.new('ShaderNodeTexCoord')\n");
        sb.Append("texco.location = (-500, 200)\n");
        sb.Append("wave = nodes.new('ShaderNodeTexWave')\n");
        sb.Append("wave.location = (-300, 200)\n");
        sb.Append("wave.wave_type = 'RINGS'\n");
        sb.Append("wave.inputs['Scale'].default_value = 6.0\n");
        sb.Append("wave.inputs['Distortion'].default_value = 2.0\n");
        sb.Append("links.new(texco.outputs['Generated'], wave.inputs['Vector'])\n");
        sb.Append("ramp = nodes.new('ShaderNodeValToRGB')\n");
        sb.Append("ramp.location = (-100, 200)\n");
        sb.Append("ramp.color_ramp.elements[0].position = 0.4\n");
        sb.Append("ramp.color_ramp.elements[1].position = 0.6\n");
        sb.Append("links.new(wave.outputs['Fac'], ramp.inputs['Fac'])\n");
        sb.Append("mix = nodes.new('ShaderNodeMixRGB')\n");
        sb.Append("mix.location = (100, 100)\n");
        sb.Append("mix.blend_type = 'MULTIPLY'\n");
        sb.Append("mix.inputs['Fac'].default_value = 1.0\n");
        sb.Append("links.new(ramp.outputs['Color'],    mix.inputs['Color1'])\n");
        sb.Append("links.new(hue_rgb.outputs['Image'], mix.inputs['Color2'])\n");
        sb.Append("emit = nodes.new('ShaderNodeEmission')\n");
        sb.Append("emit.location = (300, 100)\n");
        sb.Append("links.new(mix.outputs['Color'],     emit.inputs['Color'])\n");
        sb.Append("links.new(intensity.outputs[0],     emit.inputs['Strength'])\n");
        sb.Append("links.new(emit.outputs['Emission'], out.inputs['Surface'])\n");
    }

    private static void AppendGlowGraph(StringBuilder sb)
    {
        // LayerWeight → ColorRamp → Emission (soft bloom shell).
        sb.Append("lw = nodes.new('ShaderNodeLayerWeight')\n");
        sb.Append("lw.location = (-300, 200)\n");
        sb.Append("lw.inputs['Blend'].default_value = 0.5\n");
        sb.Append("ramp = nodes.new('ShaderNodeValToRGB')\n");
        sb.Append("ramp.location = (-100, 200)\n");
        sb.Append("ramp.color_ramp.elements[0].position = 0.0\n");
        sb.Append("ramp.color_ramp.elements[1].position = 1.0\n");
        sb.Append("links.new(lw.outputs['Facing'], ramp.inputs['Fac'])\n");
        sb.Append("mix = nodes.new('ShaderNodeMixRGB')\n");
        sb.Append("mix.location = (100, 100)\n");
        sb.Append("mix.blend_type = 'MULTIPLY'\n");
        sb.Append("mix.inputs['Fac'].default_value = 1.0\n");
        sb.Append("links.new(ramp.outputs['Color'],    mix.inputs['Color1'])\n");
        sb.Append("links.new(hue_rgb.outputs['Image'], mix.inputs['Color2'])\n");
        sb.Append("emit = nodes.new('ShaderNodeEmission')\n");
        sb.Append("emit.location = (300, 100)\n");
        sb.Append("links.new(mix.outputs['Color'],     emit.inputs['Color'])\n");
        sb.Append("links.new(intensity.outputs[0],     emit.inputs['Strength'])\n");
        sb.Append("links.new(emit.outputs['Emission'], out.inputs['Surface'])\n");
    }

    private static void AppendSmokeGraph(StringBuilder sb)
    {
        // TexCoord → NoiseTexture → ColorRamp → Principled Volume.
        sb.Append("texco = nodes.new('ShaderNodeTexCoord')\n");
        sb.Append("texco.location = (-500, 200)\n");
        sb.Append("noise = nodes.new('ShaderNodeTexNoise')\n");
        sb.Append("noise.location = (-300, 200)\n");
        sb.Append("noise.inputs['Scale'].default_value = 3.0\n");
        sb.Append("noise.inputs['Detail'].default_value = 4.0\n");
        sb.Append("links.new(texco.outputs['Generated'], noise.inputs['Vector'])\n");
        sb.Append("ramp = nodes.new('ShaderNodeValToRGB')\n");
        sb.Append("ramp.location = (-100, 200)\n");
        sb.Append("ramp.color_ramp.elements[0].position = 0.3\n");
        sb.Append("ramp.color_ramp.elements[1].position = 0.7\n");
        sb.Append("links.new(noise.outputs['Fac'], ramp.inputs['Fac'])\n");
        sb.Append("vol = nodes.new('ShaderNodePrincipledVolume')\n");
        sb.Append("vol.location = (300, 100)\n");
        sb.Append("links.new(ramp.outputs['Color'],    vol.inputs['Color'])\n");
        sb.Append("links.new(hue_rgb.outputs['Image'], vol.inputs['Emission Color'])\n");
        sb.Append("links.new(intensity.outputs[0],     vol.inputs['Density'])\n");
        sb.Append("links.new(vol.outputs['Volume'],    out.inputs['Volume'])\n");
    }

    private static (double R, double G, double B) HueToRgb(double hueDegrees)
    {
        // Pure-static HSV→RGB at S=V=1.0 for a deterministic hue swatch.
        double h = hueDegrees / 60.0;
        double c = 1.0;
        double x = c * (1.0 - Math.Abs((h % 2.0) - 1.0));
        double r, g, b;
        if      (h < 1.0) { r = c; g = x; b = 0; }
        else if (h < 2.0) { r = x; g = c; b = 0; }
        else if (h < 3.0) { r = 0; g = c; b = x; }
        else if (h < 4.0) { r = 0; g = x; b = c; }
        else if (h < 5.0) { r = x; g = 0; b = c; }
        else              { r = c; g = 0; b = x; }
        return (r, g, b);
    }

    private static string PyStr(string s)
    {
        var sb = new StringBuilder(s.Length + 2);
        sb.Append('"');
        foreach (var c in s)
        {
            switch (c)
            {
                case '\\': sb.Append("\\\\"); break;
                case '"':  sb.Append("\\\""); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                default:   sb.Append(c); break;
            }
        }
        sb.Append('"');
        return sb.ToString();
    }

    public static string Reason(string detail) => $"{Ns}|{detail}";
}
