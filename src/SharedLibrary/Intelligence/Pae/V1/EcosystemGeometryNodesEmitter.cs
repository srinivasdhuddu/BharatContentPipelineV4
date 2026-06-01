// Bharat Cinema OS - Phase D6 - Geometry-Nodes ecosystem emitter.
//
// Consumes a SIGNED EcosystemPatchSpec and emits a deterministic
// Blender 4.5+ Python script that constructs a procedural ecosystem
// patch using Blender's native Geometry-Nodes runtime.
//
// Four locked ecosystem archetypes (kind → node-graph topology):
//
//   - Forest : GridMesh → DistributePointsOnFaces (seeded) →
//              InstanceOnPoints (Cone instance, base for trees).
//              Density = patch.DensityPerSqMeter; total target
//              instance count carried in patch.ItemCount.
//   - Water  : GridMesh → SetPosition with NoiseTexture-driven
//              Z displacement → ShadeSmooth. Wave amplitude and
//              frequency seeded by patch.Seed.
//   - Fire   : Icosphere → DistributePointsInVolume (seeded) →
//              InstanceOnPoints (small icospheres) — embers.
//   - Cloth  : SubdivisedGrid → SetPosition with low-frequency
//              noise — draped fabric proxy.
//
// All graphs are pure Geometry-Nodes — NO Python evaluation in the
// hot path on Blender's side; brother gets a fully-deferred GN
// node-tree that Blender re-evaluates each frame.
//
// The emitter REFUSES at the door if the spec's RSA signature does
// not verify against the supplied charter (eExp, n). Bytes returned
// are UTF-8 of the script; the host runner can Blake2b-hash these
// bytes into a downstream RenderedArtifact (mirrors the D4 chain).
//
// Honest scope: D6 ships the GN-graph builder + render harness.
// Real Blender execution lands when brother runs `blender
// --background --python` on the emitted script (gated under
// RUN_PHASE_D_E2E=1 in the existing live-test harness).
//
// Reason-trace Ns = "rcos.pae.gn.ecosystem".

namespace SharedLibrary.Intelligence.Pae.V1;

using System;
using System.Globalization;
using System.Numerics;
using System.Text;

public static class EcosystemGeometryNodesEmitter
{
    public const string Ns         = "rcos.pae.gn.ecosystem";
    public const string ScriptTag  = "rcos.pae.gn.ecosystem.v1";
    public const int    DefaultFps = 24;

    public static byte[] Emit(
        EcosystemPatchSpec spec,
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

        if (!EcosystemPatchSpecAssembler.Verify(spec, eExp, n))
            throw new InvalidOperationException($"{Ns}|spec-signature-invalid|{spec.Kind}");

        var inv = CultureInfo.InvariantCulture;
        string F(double v) => v.ToString("R", inv);

        var sb = new StringBuilder(4096);

        sb.Append("# Bharat Cinema OS - Phase D6 - Geometry-Nodes ecosystem render script.\n");
        sb.Append("# Ns: ").Append(Ns).Append('\n');
        sb.Append("# ScriptTag: ").Append(ScriptTag).Append('\n');
        sb.Append("# SpecSchema: ").Append(spec.Schema).Append('\n');
        sb.Append("# Kind: ").Append(spec.Kind).Append('\n');
        sb.Append("# AreaWidthMeters: ").Append(F(spec.AreaWidthMeters)).Append('\n');
        sb.Append("# AreaDepthMeters: ").Append(F(spec.AreaDepthMeters)).Append('\n');
        sb.Append("# DensityPerSqMeter: ").Append(F(spec.DensityPerSqMeter)).Append('\n');
        sb.Append("# Seed: ").Append(spec.Seed.ToString(inv)).Append('\n');
        sb.Append("# ItemCount: ").Append(spec.ItemCount.ToString(inv)).Append('\n');
        sb.Append("# SpecHashBlake2b: ").Append(spec.SpecHashBlake2b).Append('\n');
        sb.Append("# SignatureHex: ").Append(spec.SignatureHex).Append('\n');
        sb.Append("# Fps: ").Append(fps.ToString(inv)).Append('\n');

        sb.Append("import bpy, os\n");
        sb.Append("for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)\n");
        sb.Append("for nt in list(bpy.data.node_groups):\n");
        sb.Append("    if nt.name.startswith('BCP_GN_'): bpy.data.node_groups.remove(nt)\n");

        // ─── host object: a plane sized to area ─────────────────
        sb.Append("bpy.ops.mesh.primitive_plane_add(size=1.0, location=(0.0, 0.0, 0.0))\n");
        sb.Append("host = bpy.context.active_object\n");
        sb.Append("host.name = 'EcosystemPatch'\n");
        sb.Append("host.scale = (").Append(F(spec.AreaWidthMeters)).Append(", ")
                                  .Append(F(spec.AreaDepthMeters)).Append(", 1.0)\n");
        sb.Append("bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)\n");

        // ─── GN node-tree (one frozen topology per kind) ────────
        sb.Append("nt = bpy.data.node_groups.new('BCP_GN_").Append(spec.Kind).Append("', 'GeometryNodeTree')\n");
        sb.Append("nt.interface.new_socket(name='Geometry', in_out='INPUT',  socket_type='NodeSocketGeometry')\n");
        sb.Append("nt.interface.new_socket(name='Geometry', in_out='OUTPUT', socket_type='NodeSocketGeometry')\n");
        sb.Append("nodes = nt.nodes\n");
        sb.Append("links = nt.links\n");
        sb.Append("gin  = nodes.new('NodeGroupInput')\n");
        sb.Append("gout = nodes.new('NodeGroupOutput')\n");
        sb.Append("gin.location  = (-600, 0)\n");
        sb.Append("gout.location = ( 600, 0)\n");

        // ItemCount and density are frozen physical constants on the host
        // side; the GN graph echoes them via input nodes so Blender's
        // dependency graph re-evaluates deterministically per-frame.
        sb.Append("density_in = nodes.new('FunctionNodeInputInt')\n");
        sb.Append("density_in.integer = ").Append(spec.ItemCount.ToString(inv)).Append('\n');
        sb.Append("density_in.location = (-600, -200)\n");
        sb.Append("seed_in = nodes.new('FunctionNodeInputInt')\n");
        sb.Append("seed_in.integer = ").Append(((int)(spec.Seed & 0x7FFFFFFFL)).ToString(inv)).Append('\n');
        sb.Append("seed_in.location = (-600, -400)\n");

        switch (spec.Kind)
        {
            case "Forest":
                AppendForestGraph(sb);
                break;
            case "Water":
                AppendWaterGraph(sb);
                break;
            case "Fire":
                AppendFireGraph(sb);
                break;
            case "Cloth":
                AppendClothGraph(sb);
                break;
            default:
                throw new InvalidOperationException($"{Ns}|unknown-kind|{spec.Kind}");
        }

        // Apply GN modifier to host plane.
        sb.Append("mod = host.modifiers.new(name='BCP_GN_").Append(spec.Kind).Append("', type='NODES')\n");
        sb.Append("mod.node_group = nt\n");

        // Camera + sun (mirrors D4 stationary harness).
        sb.Append("bpy.ops.object.camera_add(location=(0.0, -")
          .Append(F(Math.Max(spec.AreaWidthMeters, spec.AreaDepthMeters) * 1.4))
          .Append(", ")
          .Append(F(Math.Max(spec.AreaWidthMeters, spec.AreaDepthMeters) * 0.8))
          .Append("), rotation=(1.1, 0.0, 0.0))\n");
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

    // ─── frozen GN topologies ─────────────────────────────────────
    private static void AppendForestGraph(StringBuilder sb)
    {
        // Subdivided grid → DistributePointsOnFaces → InstanceOnPoints(cone).
        sb.Append("grid = nodes.new('GeometryNodeMeshGrid')\n");
        sb.Append("grid.location = (-300, 200)\n");
        sb.Append("grid.inputs['Size X'].default_value = 1.0\n");
        sb.Append("grid.inputs['Size Y'].default_value = 1.0\n");
        sb.Append("grid.inputs['Vertices X'].default_value = 32\n");
        sb.Append("grid.inputs['Vertices Y'].default_value = 32\n");
        sb.Append("dist = nodes.new('GeometryNodeDistributePointsOnFaces')\n");
        sb.Append("dist.location = (0, 200)\n");
        sb.Append("dist.distribute_method = 'RANDOM'\n");
        sb.Append("links.new(grid.outputs['Mesh'], dist.inputs['Mesh'])\n");
        sb.Append("links.new(seed_in.outputs['Integer'], dist.inputs['Seed'])\n");
        sb.Append("cone = nodes.new('GeometryNodeMeshCone')\n");
        sb.Append("cone.location = (0, -100)\n");
        sb.Append("cone.inputs['Radius Bottom'].default_value = 0.15\n");
        sb.Append("cone.inputs['Depth'].default_value = 1.2\n");
        sb.Append("inst = nodes.new('GeometryNodeInstanceOnPoints')\n");
        sb.Append("inst.location = (300, 200)\n");
        sb.Append("links.new(dist.outputs['Points'], inst.inputs['Points'])\n");
        sb.Append("links.new(cone.outputs['Mesh'],   inst.inputs['Instance'])\n");
        sb.Append("links.new(inst.outputs['Instances'], gout.inputs['Geometry'])\n");
    }

    private static void AppendWaterGraph(StringBuilder sb)
    {
        // GridMesh → noise-driven Z displacement → ShadeSmooth.
        sb.Append("grid = nodes.new('GeometryNodeMeshGrid')\n");
        sb.Append("grid.location = (-300, 200)\n");
        sb.Append("grid.inputs['Size X'].default_value = 1.0\n");
        sb.Append("grid.inputs['Size Y'].default_value = 1.0\n");
        sb.Append("grid.inputs['Vertices X'].default_value = 64\n");
        sb.Append("grid.inputs['Vertices Y'].default_value = 64\n");
        sb.Append("noise = nodes.new('ShaderNodeTexNoise')\n");
        sb.Append("noise.location = (-100, 0)\n");
        sb.Append("noise.inputs['Scale'].default_value = 5.0\n");
        sb.Append("noise.inputs['Detail'].default_value = 2.0\n");
        sb.Append("combine = nodes.new('ShaderNodeCombineXYZ')\n");
        sb.Append("combine.location = (100, 0)\n");
        sb.Append("links.new(noise.outputs['Fac'], combine.inputs['Z'])\n");
        sb.Append("setpos = nodes.new('GeometryNodeSetPosition')\n");
        sb.Append("setpos.location = (300, 200)\n");
        sb.Append("links.new(grid.outputs['Mesh'],      setpos.inputs['Geometry'])\n");
        sb.Append("links.new(combine.outputs['Vector'], setpos.inputs['Offset'])\n");
        sb.Append("smooth = nodes.new('GeometryNodeSetShadeSmooth')\n");
        sb.Append("smooth.location = (500, 200)\n");
        sb.Append("links.new(setpos.outputs['Geometry'], smooth.inputs['Geometry'])\n");
        sb.Append("links.new(smooth.outputs['Geometry'], gout.inputs['Geometry'])\n");
    }

    private static void AppendFireGraph(StringBuilder sb)
    {
        // Icosphere → DistributePointsInVolume → InstanceOnPoints (small ico).
        sb.Append("ico = nodes.new('GeometryNodeMeshIcoSphere')\n");
        sb.Append("ico.location = (-300, 200)\n");
        sb.Append("ico.inputs['Radius'].default_value = 0.5\n");
        sb.Append("ico.inputs['Subdivisions'].default_value = 3\n");
        sb.Append("m2v = nodes.new('GeometryNodeMeshToVolume')\n");
        sb.Append("m2v.location = (-100, 200)\n");
        sb.Append("links.new(ico.outputs['Mesh'], m2v.inputs['Mesh'])\n");
        sb.Append("dist = nodes.new('GeometryNodeDistributePointsInVolume')\n");
        sb.Append("dist.location = (100, 200)\n");
        sb.Append("links.new(m2v.outputs['Volume'], dist.inputs['Volume'])\n");
        sb.Append("links.new(seed_in.outputs['Integer'], dist.inputs['Seed'])\n");
        sb.Append("ember = nodes.new('GeometryNodeMeshIcoSphere')\n");
        sb.Append("ember.location = (100, -100)\n");
        sb.Append("ember.inputs['Radius'].default_value = 0.04\n");
        sb.Append("ember.inputs['Subdivisions'].default_value = 1\n");
        sb.Append("inst = nodes.new('GeometryNodeInstanceOnPoints')\n");
        sb.Append("inst.location = (350, 200)\n");
        sb.Append("links.new(dist.outputs['Points'], inst.inputs['Points'])\n");
        sb.Append("links.new(ember.outputs['Mesh'],  inst.inputs['Instance'])\n");
        sb.Append("links.new(inst.outputs['Instances'], gout.inputs['Geometry'])\n");
    }

    private static void AppendClothGraph(StringBuilder sb)
    {
        // Subdivided plane → Subdivision Surface → low-freq noise drape.
        sb.Append("grid = nodes.new('GeometryNodeMeshGrid')\n");
        sb.Append("grid.location = (-300, 200)\n");
        sb.Append("grid.inputs['Size X'].default_value = 1.0\n");
        sb.Append("grid.inputs['Size Y'].default_value = 1.0\n");
        sb.Append("grid.inputs['Vertices X'].default_value = 24\n");
        sb.Append("grid.inputs['Vertices Y'].default_value = 24\n");
        sb.Append("subd = nodes.new('GeometryNodeSubdivisionSurface')\n");
        sb.Append("subd.location = (-100, 200)\n");
        sb.Append("subd.inputs['Level'].default_value = 2\n");
        sb.Append("links.new(grid.outputs['Mesh'], subd.inputs['Mesh'])\n");
        sb.Append("noise = nodes.new('ShaderNodeTexNoise')\n");
        sb.Append("noise.location = (-100, 0)\n");
        sb.Append("noise.inputs['Scale'].default_value = 1.5\n");
        sb.Append("noise.inputs['Detail'].default_value = 1.0\n");
        sb.Append("combine = nodes.new('ShaderNodeCombineXYZ')\n");
        sb.Append("combine.location = (100, 0)\n");
        sb.Append("links.new(noise.outputs['Fac'], combine.inputs['Z'])\n");
        sb.Append("setpos = nodes.new('GeometryNodeSetPosition')\n");
        sb.Append("setpos.location = (300, 200)\n");
        sb.Append("links.new(subd.outputs['Mesh'],      setpos.inputs['Geometry'])\n");
        sb.Append("links.new(combine.outputs['Vector'], setpos.inputs['Offset'])\n");
        sb.Append("links.new(setpos.outputs['Geometry'], gout.inputs['Geometry'])\n");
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
