# Cinema OS A.6 (KAN-6) — procedural environment template builder.
#
# Run inside Blender:
#   blender -b --python build_env.py -- --spec <spec.json> --out-blend <path>
#                                       --out-thumb <path> [--hdri <hdri.exr>]
#
# Reads a JSON spec describing the environment (ground type, sky kind, key
# geometry hints, default camera + sun) and emits:
#   • template.blend   — rigged camera (parented to an empty named "CameraRig")
#                        + sun light + world HDRI texture node + basic geometry
#                        + a 1.8 m reference cube at the character anchor.
#   • thumbnail.png    — quick EEVEE preview render so the operator can see the
#                        scene without opening Blender.
#
# The spec drives the parameters; this script is engine-only. Operators can drop
# real assets (KitBash3D / Polyhaven props / handcrafted models) into
# /app/media/environments/{envId}/props/ later — the camera + lights + HDRI
# slot already exist and integrate cleanly.

import os
import sys
import json
import math
import argparse
import bpy


def _parse():
    if "--" not in sys.argv:
        sys.exit(2)
    args = sys.argv[sys.argv.index("--") + 1:]
    p = argparse.ArgumentParser()
    p.add_argument("--spec",      required=True)
    p.add_argument("--out-blend", required=True)
    p.add_argument("--out-thumb", required=True)
    p.add_argument("--hdri",      default=None)
    return p.parse_args(args)


def reset_scene():
    bpy.ops.wm.read_homefile(use_empty=True)


def make_world(spec, hdri_path):
    """World HDRI background + colour fallback. Always wires the env-tex node so
    the operator can swap the .exr later via bpy data without rebuilding nodes."""
    world = bpy.data.worlds.new("BharatWorld")
    bpy.context.scene.world = world
    world.use_nodes = True
    nt = world.node_tree
    nt.nodes.clear()
    out  = nt.nodes.new("ShaderNodeOutputWorld");  out.location = (300, 0)
    bg   = nt.nodes.new("ShaderNodeBackground");   bg.location  = (100, 0)
    envt = nt.nodes.new("ShaderNodeTexEnvironment"); envt.location = (-200, 0)
    nt.links.new(envt.outputs["Color"], bg.inputs["Color"])
    nt.links.new(bg.outputs["Background"], out.inputs["Surface"])

    sky_color = spec.get("sky", {}).get("fallback_rgb", [0.05, 0.07, 0.12])
    bg.inputs["Color"].default_value = (sky_color[0], sky_color[1], sky_color[2], 1.0)
    bg.inputs["Strength"].default_value = float(spec.get("sky", {}).get("strength", 1.0))

    if hdri_path and os.path.exists(hdri_path):
        try:
            envt.image = bpy.data.images.load(hdri_path)
            print(f"[build_env] HDRI loaded: {hdri_path}")
        except Exception as ex:                                                 # noqa: BLE001
            print(f"[build_env] HDRI load failed ({hdri_path}): {ex}")


def make_sun(spec):
    sun_spec = spec.get("sun", {})
    bpy.ops.object.light_add(type="SUN",
                             location=(sun_spec.get("loc", [5, -5, 10])))
    sun = bpy.context.object
    sun.name = "KeyLight"
    sun.data.energy = float(sun_spec.get("energy", 4.0))
    sun.data.color  = sun_spec.get("color", [1.0, 0.95, 0.85])
    rot_deg = sun_spec.get("rotation_deg", [40, 0, 35])
    sun.rotation_euler = tuple(math.radians(d) for d in rot_deg)


def make_ground(spec):
    g = spec.get("ground", {})
    kind = g.get("kind", "plane")
    if kind == "none":
        return
    size = float(g.get("size", 50.0))
    bpy.ops.mesh.primitive_plane_add(size=size, location=(0, 0, 0))
    obj = bpy.context.object
    obj.name = "Ground"
    mat = bpy.data.materials.new(f"GroundMat_{spec['id']}")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf is not None:
        rgb = g.get("color", [0.4, 0.32, 0.25])
        bsdf.inputs["Base Color"].default_value = (rgb[0], rgb[1], rgb[2], 1.0)
        bsdf.inputs["Roughness"].default_value = float(g.get("roughness", 0.85))
    obj.data.materials.append(mat)


def make_geometry_hints(spec):
    """A small set of primitive volumes hinting at the key location features —
    e.g. throne dais, columns, tree trunks. Operators replace with real assets."""
    for hint in spec.get("geometry_hints", []):
        kind = hint.get("kind", "cube")
        loc  = hint.get("loc",  [0, 0, 0])
        size = hint.get("size", [1, 1, 1])
        rot  = hint.get("rotation_deg", [0, 0, 0])
        color = hint.get("color", [0.5, 0.5, 0.5])
        count = int(hint.get("count", 1))
        spacing = hint.get("spacing", [0, 0, 0])

        for i in range(count):
            x = loc[0] + spacing[0] * i
            y = loc[1] + spacing[1] * i
            z = loc[2] + spacing[2] * i
            if kind == "cube":
                bpy.ops.mesh.primitive_cube_add(size=1.0, location=(x, y, z))
            elif kind == "cylinder":
                bpy.ops.mesh.primitive_cylinder_add(radius=size[0]/2, depth=size[2], location=(x, y, z))
            elif kind == "sphere":
                bpy.ops.mesh.primitive_uv_sphere_add(radius=size[0]/2, location=(x, y, z))
            elif kind == "cone":
                bpy.ops.mesh.primitive_cone_add(radius1=size[0]/2, depth=size[2], location=(x, y, z))
            elif kind == "torus":
                bpy.ops.mesh.primitive_torus_add(major_radius=size[0]/2, minor_radius=size[0]/8, location=(x, y, z))
            else:
                continue
            obj = bpy.context.object
            obj.scale = (size[0], size[1], size[2])
            obj.rotation_euler = tuple(math.radians(d) for d in rot)
            obj.name = hint.get("name", f"Hint_{i}")
            mat = bpy.data.materials.new(f"HintMat_{obj.name}")
            mat.use_nodes = True
            bsdf = mat.node_tree.nodes.get("Principled BSDF")
            if bsdf is not None:
                bsdf.inputs["Base Color"].default_value = (color[0], color[1], color[2], 1.0)
            obj.data.materials.append(mat)


def make_camera(spec):
    cam_spec = spec.get("camera", {})
    bpy.ops.object.empty_add(type="PLAIN_AXES", location=(0, 0, 1.4))
    rig = bpy.context.object
    rig.name = "CameraRig"
    bpy.ops.object.camera_add(location=cam_spec.get("loc", [0, -6, 1.7]))
    cam = bpy.context.object
    cam.name = "MainCamera"
    cam.data.lens = float(cam_spec.get("focal_mm", 50.0))
    rot_deg = cam_spec.get("rotation_deg", [88, 0, 0])
    cam.rotation_euler = tuple(math.radians(d) for d in rot_deg)
    cam.parent = rig
    bpy.context.scene.camera = cam


def make_character_anchor():
    """1.8 m reference cube at origin so the operator can eyeball human scale.
    Marked NoRender via cycles_visibility so it won't appear in renders."""
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0, 0, 0.9))
    cube = bpy.context.object
    cube.name = "CharacterAnchor_NoRender"
    cube.scale = (0.45, 0.25, 0.9)
    cube.hide_render = True
    cube.display_type = "WIRE"


def render_thumbnail(out_path: str, width=960, height=540):
    scene = bpy.context.scene
    scene.render.resolution_x = width
    scene.render.resolution_y = height
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.filepath = out_path
    for engine in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE", "BLENDER_WORKBENCH"):
        try:
            scene.render.engine = engine
            break
        except TypeError:
            continue
    bpy.ops.render.render(write_still=True)


def main():
    args = _parse()
    spec = json.loads(open(args.spec, "r", encoding="utf-8").read())
    print(f"[build_env] building env={spec['id']} ({spec.get('displayName','?')})")

    reset_scene()
    make_world(spec, args.hdri)
    make_sun(spec)
    make_ground(spec)
    make_geometry_hints(spec)
    make_character_anchor()
    make_camera(spec)

    os.makedirs(os.path.dirname(args.out_blend), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=args.out_blend)
    print(f"[build_env] saved {args.out_blend}")

    try:
        render_thumbnail(args.out_thumb)
        print(f"[build_env] thumbnail {args.out_thumb}")
    except Exception as ex:                                                      # noqa: BLE001
        print(f"[build_env] thumbnail render failed (non-fatal): {ex}")


if __name__ == "__main__":
    main()
