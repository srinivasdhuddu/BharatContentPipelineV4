// Bharat Cinema OS · N23 Wave N23.3 — T14 Sci-Fi Corridor scene composer.
//
// Fourth registered ISceneComposer, sibling to T7/T8/T9. Pushes the
// U.6 seam from N=3 to N=4 with a sci-fi tenant — proves the
// universal-substrate Live-runner accepts an industrial corridor
// scene without any edit to the runner kernel.
//
// Setting: Pressurised corridor on a station deck. Brushed-metal
// floor plate, ceiling pipe-rack, blast-door panel, emissive cyan
// holographic console, pulsing amber klaxon strobe, low-density
// steam plume proxy, two stand-ins (Engineer in grey utility
// jumpsuit, Drone as floating sphere). Cyan key spot + amber area
// strobe. Same argv tail as T7/T8/T9.
//
// Tenants activate this composer by setting
// `CinematicLiveMovieRunner.DefaultSceneComposer = new
//  T14SciFiCorridorBreachSceneComposer();`
// at composition root (last-write-wins). Bootstrap default remains T7.
//
// Honest gap (substitution debt): the klaxon strobe is a single
// pulsing amber area lamp, not a real strobe particle. The steam
// plume is a low-emissive scaled cylinder, not a volumetric sim.
// Both deferred to N24 fidelity work (D4-continuation).
//
// Reason-trace Ns: cinema.movie.live.composer.t14

namespace SharedLibrary.Intelligence.Movie.V1.Live.Composition.Stories;

public sealed class T14SciFiCorridorBreachSceneComposer : ISceneComposer
{
    public string ComposerId => "t14-scifi-corridor-breach";

    public string BuildBpyScript(CinematicMovieReceipt movie)
    {
        // CPython source - deterministic and ASCII.
        // argv after `--`: frames_dir total_frames width height samples
        return @"# Bharat Cinema OS N23 - procedural T14 sci-fi corridor breach stand-in scene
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

# World background - cold industrial grey-blue
world = bpy.data.worlds.new('T14World')
world.use_nodes = True
bg = world.node_tree.nodes['Background']
bg.inputs[0].default_value = (0.06, 0.08, 0.10, 1.0)
bg.inputs[1].default_value = 0.40
scene.world = world

# Corridor floor plate (long brushed-metal plane)
bpy.ops.mesh.primitive_plane_add(size=10.0, location=(0.0, 0.0, 0.0))
floor = bpy.context.active_object
floor.name = 'CorridorFloor'
floor.scale = (1.0, 2.0, 1.0)
floor_mat = bpy.data.materials.new('CorridorFloorMat')
floor_mat.diffuse_color = (0.18, 0.20, 0.22, 1.0)
floor.data.materials.append(floor_mat)

# Ceiling pipe-rack (low slab above)
bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0.0, 0.0, 3.20))
pipes = bpy.context.active_object
pipes.name = 'CeilingPipeRack'
pipes.scale = (4.50, 8.0, 0.18)
pipes_mat = bpy.data.materials.new('PipesMat')
pipes_mat.diffuse_color = (0.22, 0.24, 0.26, 1.0)
pipes.data.materials.append(pipes_mat)

# Blast-door panel (vertical slab at end of corridor)
bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0.0, 5.20, 1.40))
blast = bpy.context.active_object
blast.name = 'BlastDoorPanel'
blast.scale = (2.40, 0.18, 1.40)
blast_mat = bpy.data.materials.new('BlastDoorMat')
blast_mat.diffuse_color = (0.30, 0.22, 0.10, 1.0)
blast.data.materials.append(blast_mat)

# Holographic console (emissive cyan plane on the side wall)
bpy.ops.mesh.primitive_plane_add(size=1.0, location=(-2.10, 1.20, 1.30))
holo = bpy.context.active_object
holo.name = 'HoloConsole'
holo.scale = (0.10, 0.60, 0.50)
holo.rotation_euler = (math.radians(90.0), 0.0, math.radians(90.0))
holo_mat = bpy.data.materials.new('HoloConsoleMat')
holo_mat.use_nodes = True
try:
    holo_nodes = holo_mat.node_tree.nodes
    emit = holo_nodes.new('ShaderNodeEmission')
    emit.inputs['Color'].default_value = (0.10, 0.85, 0.92, 1.0)
    emit.inputs['Strength'].default_value = 10.0
    out = holo_nodes['Material Output']
    holo_mat.node_tree.links.new(emit.outputs['Emission'], out.inputs['Surface'])
except Exception:
    holo_mat.diffuse_color = (0.10, 0.85, 0.92, 1.0)
holo.data.materials.append(holo_mat)

# Steam plume proxy (low-emissive scaled cylinder near the vent)
bpy.ops.mesh.primitive_cylinder_add(radius=0.18, depth=1.20, location=(2.20, 2.80, 0.70))
steam = bpy.context.active_object
steam.name = 'SteamPlumeProxy'
steam_mat = bpy.data.materials.new('SteamMat')
steam_mat.diffuse_color = (0.78, 0.82, 0.86, 1.0)
steam.data.materials.append(steam_mat)

# Engineer stand-in (grey utility jumpsuit)
bpy.ops.mesh.primitive_cube_add(size=1.0, location=(-0.80, 1.40, 0.90))
engineer = bpy.context.active_object
engineer.name = 'EngineerStandin'
engineer.scale = (0.30, 0.30, 0.90)
eng_mat = bpy.data.materials.new('EngineerMat')
eng_mat.diffuse_color = (0.35, 0.38, 0.42, 1.0)
engineer.data.materials.append(eng_mat)

# Drone stand-in (floating sphere with cyan optical eye)
bpy.ops.mesh.primitive_uv_sphere_add(radius=0.20, location=(0.60, 1.80, 1.60))
drone = bpy.context.active_object
drone.name = 'DroneStandin'
drone_mat = bpy.data.materials.new('DroneMat')
drone_mat.diffuse_color = (0.20, 0.22, 0.24, 1.0)
drone.data.materials.append(drone_mat)

# Key light - cool cyan hazard spot from ceiling
bpy.ops.object.light_add(type='SPOT', location=(0.0, 1.20, 3.10))
key = bpy.context.active_object
key.name = 'HazardKey'
key.data.energy = 800.0
key.data.color = (0.55, 0.85, 0.95)
key.data.spot_size = math.radians(45.0)
key.rotation_euler = (math.radians(180.0), 0.0, 0.0)

# Strobe fill - amber emergency area lamp pulsing on the side wall
bpy.ops.object.light_add(type='AREA', location=(2.40, 1.20, 2.20))
strobe = bpy.context.active_object
strobe.name = 'AmberStrobeArea'
strobe.data.energy = 70.0
strobe.data.color = (1.00, 0.70, 0.18)
strobe.rotation_euler = (math.radians(90.0), 0.0, math.radians(-90.0))

# Camera - low angle dolly forward into the corridor toward the blast door
cam_data = bpy.data.cameras.new('CorridorCam')
cam_data.lens = 28.0
cam = bpy.data.objects.new('CorridorCam', cam_data)
scene.collection.objects.link(cam)
cam.location = (0.0, -4.20, 1.10)
cam.rotation_euler = (math.radians(82.0), 0.0, 0.0)
scene.camera = cam

# Camera dolly forward as corridor breach unfolds
cam.keyframe_insert(data_path='location', frame=1)
cam.location = (0.0, -3.40, 1.05)
cam.keyframe_insert(data_path='location', frame=total_frames)

# Engineer steps toward holo console
engineer.keyframe_insert(data_path='location', frame=1)
engineer.location = (-1.20, 1.30, 0.90)
engineer.keyframe_insert(data_path='location', frame=total_frames)

# Drone hovers slightly forward
drone.keyframe_insert(data_path='location', frame=1)
drone.location = (0.80, 1.95, 1.65)
drone.keyframe_insert(data_path='location', frame=total_frames)

# Amber strobe intensity pulse (decoy keyframes on energy)
strobe.data.keyframe_insert(data_path='energy', frame=1)
strobe.data.energy = 180.0
strobe.data.keyframe_insert(data_path='energy', frame=total_frames // 2)
strobe.data.energy = 70.0
strobe.data.keyframe_insert(data_path='energy', frame=total_frames)

# Render loop
for f in range(1, total_frames + 1):
    scene.frame_set(f)
    scene.render.filepath = os.path.join(frames_dir, 'frame_%04d.png' % f)
    bpy.ops.render.render(write_still=True)
";
    }
}
