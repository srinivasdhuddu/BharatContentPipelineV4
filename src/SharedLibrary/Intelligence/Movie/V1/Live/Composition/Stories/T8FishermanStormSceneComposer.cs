// Bharat Cinema OS · N19 Wave N19.3 — T8 Fisherman-Storm scene composer.
//
// Second registered ISceneComposer, sibling to the T7 pilot composer.
// Proves the universal-substrate Live-runner accepts a genre-different
// scene without any edit to the runner kernel.
//
// Setting: Indian coastal village at sunset. Sand-plane ground, small
// wooden-boat box primitive on the sand, two humanoid stand-ins
// (fisherman taller/weathered-brown, child smaller/lighter), procedural
// sky with storm-grey horizon. ASCII-safe argv-compatible Blender 5.1
// script — same `frames_dir total_frames width height samples` tail as
// the T7 composer.
//
// Tenants activate this composer by setting
// `CinematicLiveMovieRunner.DefaultSceneComposer = new
//  T8FishermanStormSceneComposer();`
// at composition root (last-write-wins). The bootstrap default remains
// the T7 pilot.
//
// Reason-trace Ns: cinema.movie.live.composer.t8

using SharedLibrary.Intelligence.Movie.V1;

namespace SharedLibrary.Intelligence.Movie.V1.Live.Composition.Stories;

public sealed class T8FishermanStormSceneComposer : ISceneComposer
{
    public string ComposerId => "t8-fisherman-storm";

    public string BuildBpyScript(CinematicMovieReceipt movie)
    {
        // CPython source - deterministic and ASCII.
        // argv after `--`: frames_dir total_frames width height samples
        return @"# Bharat Cinema OS N19 - procedural T8 coastal-storm stand-in scene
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

# World background - storm-grey horizon over a warm coastal sunset
world = bpy.data.worlds.new('T8World')
world.use_nodes = True
bg = world.node_tree.nodes['Background']
bg.inputs[0].default_value = (0.32, 0.36, 0.42, 1.0)
bg.inputs[1].default_value = 0.70
scene.world = world

# Sand plane (ground)
bpy.ops.mesh.primitive_plane_add(size=20.0, location=(0.0, 0.0, 0.0))
sand = bpy.context.active_object
sand.name = 'SandPlane'
sand_mat = bpy.data.materials.new('SandMat')
sand_mat.diffuse_color = (0.78, 0.66, 0.46, 1.0)
sand.data.materials.append(sand_mat)

# Wooden boat (box primitive, half-buried in sand)
bpy.ops.mesh.primitive_cube_add(size=1.0, location=(1.6, -0.4, 0.20))
boat = bpy.context.active_object
boat.name = 'WoodenBoat'
boat.scale = (1.40, 0.55, 0.30)
boat_mat = bpy.data.materials.new('BoatMat')
boat_mat.diffuse_color = (0.40, 0.24, 0.14, 1.0)
boat.data.materials.append(boat_mat)

# Fisherman stand-in (taller, weathered-brown cube column)
bpy.ops.mesh.primitive_cube_add(size=1.0, location=(-1.20, 0.0, 0.90))
fisherman = bpy.context.active_object
fisherman.name = 'FishermanStandin'
fisherman.scale = (0.30, 0.30, 0.90)
fish_mat = bpy.data.materials.new('FishermanMat')
fish_mat.diffuse_color = (0.55, 0.36, 0.22, 1.0)
fisherman.data.materials.append(fish_mat)

# Child stand-in (smaller, lighter cube column)
bpy.ops.mesh.primitive_cube_add(size=1.0, location=(-2.10, 0.35, 0.55))
child = bpy.context.active_object
child.name = 'ChildStandin'
child.scale = (0.22, 0.22, 0.55)
child_mat = bpy.data.materials.new('ChildMat')
child_mat.diffuse_color = (0.95, 0.84, 0.66, 1.0)
child.data.materials.append(child_mat)

# Key light - warm low sun raking from camera-left
bpy.ops.object.light_add(type='SUN', location=(-6.0, -3.0, 5.0))
key = bpy.context.active_object
key.name = 'CoastalKeySun'
key.data.energy = 4.0
key.data.color = (1.0, 0.78, 0.55)

# Fill light - cool storm-side ambience
bpy.ops.object.light_add(type='SUN', location=(4.0, 4.0, 4.5))
fill = bpy.context.active_object
fill.name = 'StormFillSun'
fill.data.energy = 1.4
fill.data.color = (0.62, 0.72, 0.92)

# Camera - slow push-in from sand level looking at fisherman + boat
cam_data = bpy.data.cameras.new('CoastalCam')
cam_data.lens = 38.0
cam = bpy.data.objects.new('CoastalCam', cam_data)
scene.collection.objects.link(cam)
cam.location = (-4.5, -4.0, 1.30)
cam.rotation_euler = (math.radians(82.0), 0.0, math.radians(-42.0))
scene.camera = cam

# Animate camera dolly forward across the shot
cam.keyframe_insert(data_path='location', frame=1)
cam.location = (-3.6, -3.2, 1.20)
cam.keyframe_insert(data_path='location', frame=total_frames)

# Animate the child shifting half a step back as the storm grows
child.keyframe_insert(data_path='location', frame=1)
child.location = (-2.30, 0.55, 0.55)
child.keyframe_insert(data_path='location', frame=total_frames)

# Animate fisherman steadying the boat (tilt + small shift)
fisherman.keyframe_insert(data_path='location', frame=1)
fisherman.location = (-1.05, -0.05, 0.90)
fisherman.keyframe_insert(data_path='location', frame=total_frames)

# Render loop
for f in range(1, total_frames + 1):
    scene.frame_set(f)
    scene.render.filepath = os.path.join(frames_dir, 'frame_%04d.png' % f)
    bpy.ops.render.render(write_still=True)
";
    }
}
