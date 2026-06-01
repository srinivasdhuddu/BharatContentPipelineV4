// Bharat Cinema OS \u00b7 N18 Phase U Wave U.6 \u2014 T7 Krishna/Arjuna pilot scene composer.  // FORBIDDEN-LITERAL-ALLOWED: file-header line naming the T7 pilot composer surface it ships.
//
// This file holds the bootstrap pilot Blender 5.1 scene for the
// CinematicLiveMovieRunner. The Python source is preserved
// BYTE-IDENTICAL from the pre-U.6 embedded `BuildBpyScript()` in
// `CinematicLiveMovieRunner.cs` so:
//   \u2022 No frame-count / framerate / resolution drift.
//   \u2022 No mp4 byte-output drift (same script \u2192 same render \u2192 same hash).
//   \u2022 Live-render fixtures (`CinematicLiveMovieRunnerLiveTests`)
//     continue to validate signed receipts byte-for-byte.
//
// The runner kernel is now story-agnostic. Tenants register their own
// `ISceneComposer` by setting
// `CinematicLiveMovieRunner.DefaultSceneComposer = new ...`
// at composition root (last-write-wins).
//
// Reason-trace Ns: cinema.movie.live.composer.t7

using SharedLibrary.Intelligence.Movie.V1;

namespace SharedLibrary.Intelligence.Movie.V1.Live.Composition.Stories;

public sealed class T7KrishnaArjunaSceneComposer : ISceneComposer
{
    public string ComposerId => "t7-krishna-arjuna";

    public string BuildBpyScript(CinematicMovieReceipt movie)
    {
        // CPython source - keep deterministic and ASCII.
        // argv after `--`: frames_dir total_frames width height samples
        return @"# Bharat Cinema OS M7b - procedural T7 stand-in scene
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

# World background - warm dawn tone
world = bpy.data.worlds.new('T7World')
world.use_nodes = True
bg = world.node_tree.nodes['Background']
bg.inputs['Color'].default_value = (0.04, 0.05, 0.10, 1.0)
bg.inputs['Strength'].default_value = 0.6
scene.world = world

# Ground plane (earth)
bpy.ops.mesh.primitive_plane_add(size=40, location=(0,0,0))
plane = bpy.context.object
plane.name = 'KurukshetraGround'
mat_g = bpy.data.materials.new('GroundMat')
mat_g.use_nodes = True
mat_g.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (0.20, 0.16, 0.12, 1.0)
mat_g.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value = 0.85
plane.data.materials.append(mat_g)

# Krishna stand-in (deep blue, slight peacock metallic)
bpy.ops.mesh.primitive_cube_add(size=1.6, location=(-1.8, 0.0, 0.8))
krishna = bpy.context.object
krishna.name = 'KrishnaStandin'
mat_k = bpy.data.materials.new('KrishnaMat')
mat_k.use_nodes = True
pk = mat_k.node_tree.nodes['Principled BSDF']
pk.inputs['Base Color'].default_value = (0.08, 0.20, 0.78, 1.0)
pk.inputs['Metallic'].default_value = 0.40
pk.inputs['Roughness'].default_value = 0.30
krishna.data.materials.append(mat_k)

# Crown sphere on Krishna
bpy.ops.mesh.primitive_uv_sphere_add(radius=0.30, location=(-1.8, 0.0, 1.80))
krishna_crown = bpy.context.object
krishna_crown.name = 'KrishnaCrown'
mat_kc = bpy.data.materials.new('KrishnaCrownMat')
mat_kc.use_nodes = True
pk2 = mat_kc.node_tree.nodes['Principled BSDF']
pk2.inputs['Base Color'].default_value = (0.95, 0.78, 0.20, 1.0)
pk2.inputs['Metallic'].default_value = 0.85
pk2.inputs['Roughness'].default_value = 0.18
krishna_crown.data.materials.append(mat_kc)
krishna_crown.parent = krishna

# Arjuna stand-in (warrior gold/bronze)
bpy.ops.mesh.primitive_cube_add(size=1.6, location=(1.8, 0.0, 0.8))
arjuna = bpy.context.object
arjuna.name = 'ArjunaStandin'
mat_a = bpy.data.materials.new('ArjunaMat')
mat_a.use_nodes = True
pa = mat_a.node_tree.nodes['Principled BSDF']
pa.inputs['Base Color'].default_value = (0.85, 0.55, 0.10, 1.0)
pa.inputs['Metallic'].default_value = 0.65
pa.inputs['Roughness'].default_value = 0.32
arjuna.data.materials.append(mat_a)

# Arjuna bow (cylinder)
bpy.ops.mesh.primitive_cylinder_add(radius=0.05, depth=2.0, location=(2.55, 0.0, 1.2), rotation=(0, math.radians(15), 0))
bow = bpy.context.object
bow.name = 'ArjunaBow'
mat_b = bpy.data.materials.new('BowMat')
mat_b.use_nodes = True
pb = mat_b.node_tree.nodes['Principled BSDF']
pb.inputs['Base Color'].default_value = (0.35, 0.18, 0.06, 1.0)
pb.inputs['Roughness'].default_value = 0.55
bow.data.materials.append(mat_b)
bow.parent = arjuna

# Sun light (key)
bpy.ops.object.light_add(type='SUN', location=(6, -4, 10))
sun = bpy.context.object
sun.data.energy = 3.8
sun.data.color = (1.0, 0.92, 0.78)
sun.rotation_euler = (math.radians(55), 0, math.radians(35))

# Area fill light - rim from behind
bpy.ops.object.light_add(type='AREA', location=(0, 6, 5))
area = bpy.context.object
area.data.energy = 450.0
area.data.size = 6.0
area.data.color = (0.55, 0.65, 1.0)
area.rotation_euler = (math.radians(115), 0, 0)

# Camera with slow dolly
bpy.ops.object.camera_add(location=(0, -9.0, 2.6), rotation=(math.radians(80), 0, 0))
cam = bpy.context.object
cam.data.lens = 50.0
scene.camera = cam

# Animate: dolly in slightly, krishna gentle turn, arjuna breathing
cam.location = (-0.5, -10.0, 2.5)
cam.keyframe_insert(data_path='location', frame=1)
cam.location = ( 1.2, -7.5,  2.9)
cam.keyframe_insert(data_path='location', frame=total_frames)

krishna.rotation_euler = (0, 0, 0)
krishna.keyframe_insert(data_path='rotation_euler', frame=1)
krishna.rotation_euler = (0, 0, math.radians(12))
krishna.keyframe_insert(data_path='rotation_euler', frame=total_frames)

arjuna.scale = (1.00, 1.00, 1.00)
arjuna.keyframe_insert(data_path='scale', frame=1)
arjuna.scale = (1.00, 1.00, 1.04)
arjuna.keyframe_insert(data_path='scale', frame=total_frames // 2)
arjuna.scale = (1.00, 1.00, 1.00)
arjuna.keyframe_insert(data_path='scale', frame=total_frames)

# Default bezier interpolation; setting per-fcurve keyframe types
# is API-unstable across Blender 5.x action slot reorganisations.

# Render
os.makedirs(frames_dir, exist_ok=True)
scene.render.filepath = os.path.join(frames_dir, 'frame_')
scene.render.image_settings.file_format = 'PNG'
bpy.ops.render.render(animation=True)
print('BHARAT_M7B_RENDER_DONE frames=' + str(total_frames))
";
    }
}
