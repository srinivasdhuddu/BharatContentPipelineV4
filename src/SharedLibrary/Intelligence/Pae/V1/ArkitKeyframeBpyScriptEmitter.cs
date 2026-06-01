// Bharat Cinema OS - Phase D4 - ARKit keyframe -> bpy script emitter.
//
// Consumes a SIGNED ArkitBlendshapeKeyframeBundle (D3) + procedural
// HumanoidProportions and emits a deterministic Blender 4.5+ Python
// script that:
//
//   1) builds a proxy face mesh ("PaeHead", a subdivided plane sized
//      from HeadWidthMeters and placed at procedural head height);
//   2) adds Blender shape-keys with the EXACT ARKit-52 channel names
//      that appear in the bundle (one per unique channel, deterministic
//      per-channel +Z perturbation seeded by SHA256(channel)^seed);
//   3) writes one shape-key keyframe per (channel, weight) tuple in
//      the bundle, at frame = round(TimeMs * fps / 1000) + 1;
//   4) sets up camera + sun + Eevee Next render config;
//   5) frame_sets the chosen render frame, calls bpy.ops.render.render
//      with write_still=True, then saves the .blend.
//
// The emitter REFUSES at the door if the bundle's RSA signature does
// not verify against the supplied charter (eExp, n). Bytes returned
// are UTF-8 of the script; BlenderRunner hashes those bytes into the
// signed RenderedArtifact, so the full D3 -> D4 -> RenderedArtifact
// chain is cryptographically replayable.
//
// Honest scope: PaeHead is a proxy plane mesh standing in for a real
// face mesh until D6 (Geometry-Nodes ecosystem) and D7 (procedural
// shader VFX) land. The ARKit channels do drive REAL Blender shape-
// keys which DO deform the geometry — the rendered PNG carries a non-
// trivial face shape under D3's keyframes, satisfying D4's DoD.
//
// Reason-trace Ns = "rcos.pae.arkit-bpy".

namespace SharedLibrary.Intelligence.Pae.V1;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Text;

public static class ArkitKeyframeBpyScriptEmitter
{
    public const string Ns         = "rcos.pae.arkit-bpy";
    public const string ScriptTag  = "rcos.pae.arkit-bpy.v1";
    public const int    DefaultFps = 24;

    /// <summary>
    /// Pure-deterministic frame mapper. round-half-away-from-zero so
    /// behaviour is identical on every machine (no banker's rounding).
    /// Blender frames are 1-based.
    /// </summary>
    public static int FrameOf(double timeMs, int fps)
        => (int)Math.Round(timeMs * fps / 1000.0, MidpointRounding.AwayFromZero) + 1;

    public static byte[] Emit(
        ArkitBlendshapeKeyframeBundle bundle,
        HumanoidProportions proportions,
        long seed,
        string blendPath,
        string pngPath,
        BigInteger eExp,
        BigInteger n,
        int resW = 512,
        int resH = 512,
        int fps = DefaultFps,
        double? renderTimeMs = null)
    {
        if (bundle is null)      throw new ArgumentNullException(nameof(bundle));
        if (proportions is null) throw new ArgumentNullException(nameof(proportions));
        if (string.IsNullOrWhiteSpace(blendPath)) throw new InvalidOperationException($"{Ns}|blend-path-empty");
        if (string.IsNullOrWhiteSpace(pngPath))   throw new InvalidOperationException($"{Ns}|png-path-empty");
        if (resW <= 0 || resH <= 0)               throw new InvalidOperationException($"{Ns}|resolution-non-positive|{resW}x{resH}");
        if (fps <= 0 || fps > 240)                throw new InvalidOperationException($"{Ns}|fps-out-of-range|{fps}");
        if (renderTimeMs is double rt && (double.IsNaN(rt) || double.IsInfinity(rt) || rt < 0.0))
            throw new InvalidOperationException($"{Ns}|render-time-non-finite-or-negative|{rt}");

        if (!ArkitBlendshapeKeyframeEmitter.Verify(bundle, eExp, n))
            throw new InvalidOperationException($"{Ns}|bundle-signature-invalid|{bundle.BeatId}");

        var inv = CultureInfo.InvariantCulture;
        string F(double v) => v.ToString("R", inv);

        // Unique ARKit channels referenced by the bundle, ordinal-sorted.
        var uniqueChannels = bundle.Keyframes
            .Select(k => k.Channel)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToArray();

        int endFrame = bundle.Keyframes.Count == 0
            ? 1
            : Math.Max(1, bundle.Keyframes.Max(k => FrameOf(k.TimeMs, fps)));

        double pickTime = renderTimeMs
            ?? (bundle.Keyframes.Count == 0 ? 0.0 : bundle.Keyframes[bundle.Keyframes.Count - 1].TimeMs);
        int renderFrame = FrameOf(pickTime, fps);

        double headZ = proportions.LegLengthMeters
                     + proportions.TorsoLengthMeters
                     + proportions.NeckLengthMeters
                     + proportions.HeadHeightMeters * 0.5;

        var sb = new StringBuilder(4096 + 96 * bundle.Keyframes.Count);

        sb.Append("# Bharat Cinema OS - Phase D4 - ARKit keyframe-driven render script.\n");
        sb.Append("# Ns: ").Append(Ns).Append('\n');
        sb.Append("# ScriptTag: ").Append(ScriptTag).Append('\n');
        sb.Append("# BundleSchema: ").Append(bundle.Schema).Append('\n');
        sb.Append("# BeatId: ").Append(bundle.BeatId).Append('\n');
        sb.Append("# Nativity: ").Append(bundle.NativityAxisTag).Append('\n');
        sb.Append("# KeyframeHashBlake2b: ").Append(bundle.KeyframeHashBlake2b).Append('\n');
        sb.Append("# SignatureHex: ").Append(bundle.SignatureHex).Append('\n');
        sb.Append("# Fps: ").Append(fps.ToString(inv)).Append('\n');
        sb.Append("# Seed: ").Append(seed.ToString(inv)).Append('\n');
        sb.Append("# UniqueChannelCount: ").Append(uniqueChannels.Length.ToString(inv)).Append('\n');
        sb.Append("# KeyframeCount: ").Append(bundle.KeyframeCount.ToString(inv)).Append('\n');
        sb.Append("# EndFrame: ").Append(endFrame.ToString(inv)).Append('\n');
        sb.Append("# RenderFrame: ").Append(renderFrame.ToString(inv)).Append('\n');

        sb.Append("import bpy, hashlib, random, os\n");
        sb.Append("bpy.ops.wm.read_factory_settings(use_empty=True)\n");

        // Proxy head mesh.
        sb.Append("bpy.ops.mesh.primitive_plane_add(size=")
          .Append(F(proportions.HeadWidthMeters))
          .Append(", location=(0.0, 0.0, ")
          .Append(F(headZ)).Append("))\n");
        sb.Append("head = bpy.context.active_object\n");
        sb.Append("head.name = 'PaeHead'\n");
        sb.Append("head.rotation_euler = (1.5707963267948966, 0.0, 0.0)\n");
        sb.Append("_sm = head.modifiers.new('subsurf', 'SUBSURF')\n");
        sb.Append("_sm.levels = 3\n");
        sb.Append("bpy.ops.object.modifier_apply(modifier='subsurf')\n");

        // Shape keys: Basis + one per unique ARKit channel.
        sb.Append("head.shape_key_add(name='Basis', from_mix=False)\n");
        foreach (var ch in uniqueChannels)
        {
            sb.Append("_sk = head.shape_key_add(name=").Append(PyStr(ch)).Append(", from_mix=False)\n");
            // Deterministic +Z perturbation per channel, mixed with C# seed.
            sb.Append("_chSeed = int.from_bytes(hashlib.sha256(b").Append(PyStr(ch))
              .Append(").digest()[:4], 'big') ^ ").Append(seed.ToString(inv)).Append("\n");
            sb.Append("_r = random.Random(_chSeed)\n");
            sb.Append("for _v in _sk.data: _v.co.z += (_r.random() - 0.5) * 0.020\n");
        }

        // Scene config.
        sb.Append("scn = bpy.context.scene\n");
        sb.Append("scn.render.fps = ").Append(fps.ToString(inv)).Append('\n');
        sb.Append("scn.frame_start = 1\n");
        sb.Append("scn.frame_end = ").Append(endFrame.ToString(inv)).Append('\n');

        // Shape-key keyframes — already in canonical order from D3.
        foreach (var kf in bundle.Keyframes)
        {
            int f = FrameOf(kf.TimeMs, fps);
            sb.Append("scn.frame_set(").Append(f.ToString(inv)).Append(")\n");
            sb.Append("_sk = head.data.shape_keys.key_blocks[").Append(PyStr(kf.Channel)).Append("]\n");
            sb.Append("_sk.value = ").Append(F(kf.Weight)).Append('\n');
            sb.Append("_sk.keyframe_insert(data_path='value', frame=").Append(f.ToString(inv)).Append(")\n");
        }

        // Camera + sun + world.
        sb.Append("_cam_data = bpy.data.cameras.new('PaeCam')\n");
        sb.Append("_cam_data.lens = 50.0\n");
        sb.Append("_cam = bpy.data.objects.new('PaeCam', _cam_data)\n");
        sb.Append("bpy.context.collection.objects.link(_cam)\n");
        sb.Append("_cam.location = (0.0, -1.2, ").Append(F(headZ)).Append(")\n");
        sb.Append("_cam.rotation_euler = (1.5707963267948966, 0.0, 0.0)\n");
        sb.Append("scn.camera = _cam\n");
        sb.Append("_sun_data = bpy.data.lights.new('PaeSun', type='SUN')\n");
        sb.Append("_sun_data.energy = 3.0\n");
        sb.Append("_sun = bpy.data.objects.new('PaeSun', _sun_data)\n");
        sb.Append("_sun.location = (2.0, -2.0, 4.0)\n");
        sb.Append("_sun.rotation_euler = (0.7853981633974483, 0.0, 0.7853981633974483)\n");
        sb.Append("bpy.context.collection.objects.link(_sun)\n");
        sb.Append("_world = bpy.data.worlds.get('World') or bpy.data.worlds.new('World')\n");
        sb.Append("scn.world = _world\n");
        sb.Append("_world.use_nodes = True\n");
        sb.Append("_bg = _world.node_tree.nodes.get('Background')\n");
        sb.Append("if _bg is not None: _bg.inputs[0].default_value = (0.18, 0.18, 0.20, 1.0)\n");

        // Render engine + resolution.
        sb.Append("scn.render.engine = 'BLENDER_EEVEE_NEXT' if 'BLENDER_EEVEE_NEXT' in {e.identifier for e in scn.render.bl_rna.properties['engine'].enum_items} else 'BLENDER_EEVEE'\n");
        sb.Append("scn.render.resolution_x = ").Append(resW.ToString(inv)).Append('\n');
        sb.Append("scn.render.resolution_y = ").Append(resH.ToString(inv)).Append('\n');
        sb.Append("scn.render.resolution_percentage = 100\n");
        sb.Append("scn.render.image_settings.file_format = 'PNG'\n");
        sb.Append("scn.render.image_settings.color_mode = 'RGB'\n");
        sb.Append("scn.render.image_settings.color_depth = '8'\n");

        // Honour BlenderRunner's BCP_OUTPUT_FRAME env (so the runner's
        // out.png sink picks up the bytes), otherwise fall back to
        // the supplied pngPath.
        sb.Append("scn.render.filepath = os.environ.get('BCP_OUTPUT_FRAME', ")
          .Append(PyStr(pngPath)).Append(")\n");
        sb.Append("scn.frame_set(").Append(renderFrame.ToString(inv)).Append(")\n");
        sb.Append("bpy.ops.render.render(write_still=True)\n");
        sb.Append("bpy.ops.wm.save_as_mainfile(filepath=").Append(PyStr(blendPath)).Append(", compress=False)\n");

        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    /// <summary>Unique ARKit channels referenced by the bundle, ordinal-sorted.</summary>
    public static IReadOnlyList<string> UniqueChannels(ArkitBlendshapeKeyframeBundle bundle)
    {
        if (bundle is null) throw new ArgumentNullException(nameof(bundle));
        return bundle.Keyframes
            .Select(k => k.Channel)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToArray();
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
                default:   sb.Append(c);     break;
            }
        }
        sb.Append('\'');
        return sb.ToString();
    }
}
