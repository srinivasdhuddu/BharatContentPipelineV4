// Bharat Cinema OS · N20 Wave N20.4 — T9 Detective Rain-Alley scene composer.
//
// Third registered ISceneComposer, sibling to the T7 pilot composer
// and the T8 coastal-storm composer. Proves the universal-substrate
// Live-runner accepts a non-Hindu / non-Indian-rooted scene without
// any edit to the runner kernel.
//
// Setting: Late-night rainy back-alley in a generic city. Wet-asphalt
// ground plane, fire-escape column silhouette, emissive neon-sign
// plane, two humanoid stand-ins (detective taller in dark coat,
// informant slimmer in grey hoodie), cool-key spot + magenta neon-fill
// area lamp. ASCII-safe argv-compatible Blender 5.1 script — same
// `frames_dir total_frames width height samples` tail as T7 / T8.
//
// Tenants activate this composer by setting
// `CinematicLiveMovieRunner.DefaultSceneComposer = new
//  T9DetectiveRainAlleySceneComposer();`
// at composition root (last-write-wins). The bootstrap default remains
// the T7 pilot.
//
// Honest gap (documented as substitution debt): rain particles are
// NOT rendered as real Blender particle systems; the wet-asphalt look
// is conveyed by the diffuse colour only. A real rain pass is a N21
// renderability concern, not a substrate one.
//
// Reason-trace Ns: cinema.movie.live.composer.t9

using SharedLibrary.Intelligence.Movie.V1;

namespace SharedLibrary.Intelligence.Movie.V1.Live.Composition.Stories;

public sealed class T9DetectiveRainAlleySceneComposer : ISceneComposer
{
    public string ComposerId => "t9-detective-rain-alley";

    public string BuildBpyScript(CinematicMovieReceipt movie)
    {
        // CPython source - deterministic and ASCII.
        // argv after `--`: frames_dir total_frames width height samples
        return @"# Bharat Cinema OS N20 - procedural T9 noir-rain-alley stand-in scene
import bpy, sys, math, os

argv = sys.argv[sys.argv.index('--') + 1:]
frames_dir   = argv[0]
total_frames = int(argv[1])
width        = int(argv[2])
height       = int(argv[3])
samples      = int(argv[4])

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.engine = 'BLENDER_EEVEE'
scene.render.resolution_x = width
scene.render.resolution_y = height
scene.render.resolution_percentage = 100
scene.render.film_transparent = False
scene.render.image_settings.file_format = 'PNG'
scene.render.image_settings.color_mode = 'RGB'
try:
    scene.eevee.taa_render_samples = samples
except Exception:
    pass
scene.frame_start = 1
scene.frame_end = total_frames

# World background - deep midnight noir
world = bpy.data.worlds.new('T9World')
world.use_nodes = True
bg = world.node_tree.nodes['Background']
bg.inputs[0].default_value = (0.04, 0.05, 0.08, 1.0)
bg.inputs[1].default_value = 0.30
scene.world = world

# Wet asphalt ground plane (low diffuse, near-black)
bpy.ops.mesh.primitive_plane_add(size=20.0, location=(0.0, 0.0, 0.0))
asphalt = bpy.context.active_object
asphalt.name = 'WetAsphaltPlane'
asphalt_mat = bpy.data.materials.new('WetAsphaltMat')
asphalt_mat.diffuse_color = (0.08, 0.08, 0.10, 1.0)
asphalt.data.materials.append(asphalt_mat)

# Fire-escape silhouette (tall thin column on the alley wall side)
bpy.ops.mesh.primitive_cube_add(size=1.0, location=(2.20, 0.0, 1.80))
fire_escape = bpy.context.active_object
fire_escape.name = 'FireEscapeColumn'
fire_escape.scale = (0.10, 0.30, 1.80)
fe_mat = bpy.data.materials.new('FireEscapeMat')
fe_mat.diffuse_color = (0.05, 0.05, 0.06, 1.0)
fire_escape.data.materials.append(fe_mat)

# Neon sign plane (emissive magenta panel hung high on the alley wall)
bpy.ops.mesh.primitive_plane_add(size=1.0, location=(2.10, 0.20, 2.40))
neon = bpy.context.active_object
neon.name = 'NeonSignPlane'
neon.scale = (0.90, 0.10, 0.40)
neon.rotation_euler = (math.radians(90.0), 0.0, math.radians(90.0))
neon_mat = bpy.data.materials.new('NeonMat')
neon_mat.use_nodes = True
try:
    neon_nodes = neon_mat.node_tree.nodes
    emit = neon_nodes.new('ShaderNodeEmission')
    emit.inputs['Color'].default_value = (0.95, 0.18, 0.78, 1.0)
    emit.inputs['Strength'].default_value = 12.0
    out = neon_nodes['Material Output']
    neon_mat.node_tree.links.new(emit.outputs['Emission'], out.inputs['Surface'])
except Exception:
    neon_mat.diffuse_color = (0.95, 0.18, 0.78, 1.0)
neon.data.materials.append(neon_mat)

# Detective stand-in (taller, dark coat)
bpy.ops.mesh.primitive_cube_add(size=1.0, location=(-1.40, 0.0, 0.95))
detective = bpy.context.active_object
detective.name = 'DetectiveStandin'
detective.scale = (0.32, 0.32, 0.95)
det_mat = bpy.data.materials.new('DetectiveMat')
det_mat.diffuse_color = (0.10, 0.10, 0.12, 1.0)
detective.data.materials.append(det_mat)

# Informant stand-in (slimmer, grey hoodie)
bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0.40, 0.20, 0.88))
informant = bpy.context.active_object
informant.name = 'InformantStandin'
informant.scale = (0.26, 0.26, 0.88)
inf_mat = bpy.data.materials.new('InformantMat')
inf_mat.diffuse_color = (0.32, 0.32, 0.34, 1.0)
informant.data.materials.append(inf_mat)

# Key light - cool overhead spot above the handoff
bpy.ops.object.light_add(type='SPOT', location=(-0.40, 0.0, 4.20))
key = bpy.context.active_object
key.name = 'NoirKeySpot'
key.data.energy = 600.0
key.data.color = (0.68, 0.78, 0.95)
key.data.spot_size = math.radians(40.0)
key.rotation_euler = (math.radians(180.0), 0.0, 0.0)

# Fill light - magenta neon spill (area lamp echoing the neon panel)
bpy.ops.object.light_add(type='AREA', location=(2.40, 0.20, 2.20))
fill = bpy.context.active_object
fill.name = 'NeonFillArea'
fill.data.energy = 50.0
fill.data.color = (0.95, 0.34, 0.82)
fill.rotation_euler = (math.radians(90.0), 0.0, math.radians(90.0))

# Camera - low angle looking up the alley toward the neon
cam_data = bpy.data.cameras.new('AlleyCam')
cam_data.lens = 35.0
cam = bpy.data.objects.new('AlleyCam', cam_data)
scene.collection.objects.link(cam)
cam.location = (-3.60, -3.40, 1.10)
cam.rotation_euler = (math.radians(80.0), 0.0, math.radians(-40.0))
scene.camera = cam

# Animate camera dolly forward as the rain intensifies
cam.keyframe_insert(data_path='location', frame=1)
cam.location = (-2.80, -2.80, 1.05)
cam.keyframe_insert(data_path='location', frame=total_frames)

# Animate the detective stepping closer to the informant
detective.keyframe_insert(data_path='location', frame=1)
detective.location = (-1.05, 0.10, 0.95)
detective.keyframe_insert(data_path='location', frame=total_frames)

# Animate the informant offering the envelope (slight forward hand)
informant.keyframe_insert(data_path='location', frame=1)
informant.location = (0.20, 0.25, 0.88)
informant.keyframe_insert(data_path='location', frame=total_frames)

# Render loop
for f in range(1, total_frames + 1):
    scene.frame_set(f)
    scene.render.filepath = os.path.join(frames_dir, 'frame_%04d.png' % f)
    bpy.ops.render.render(write_still=True)
";
    }
}
