# Cinema OS A.5 (KAN-8 + KAN-34) — seed_humanoid.py
#
# Procedurally builds a primitive humanoid mesh and rigs it with Blender's
# built-in Rigify metarig (FREE, no paid addons) so the Cinematic3D
# dispatcher always has a real rigged .blend on disk for any character id.
#
# Run:
#   blender -b --python seed_humanoid.py -- \
#       --out /app/media/firstmovie/rigging/<id>.rigged.blend \
#       --character-id <id> \
#       --color-r 0.2 --color-g 0.4 --color-b 0.9
#
# Output: a .blend file containing
#   - One MESH "<id>_body" (joined humanoid primitives) with a tinted material.
#   - One ARMATURE "<id>_rig" (Rigify-generated rig) parented to the mesh
#     with automatic weights.
#
# This produces a deliberately crude grey-blue placeholder humanoid — the
# point is that the Cinematic3D pipeline can be honestly executed end-to-end
# without licensed character meshes. Visual polish (textures, retopo,
# Mixamo-style proportions) is operator follow-up after KAN-34 closes.

import os
import sys
import argparse

import bpy
import addon_utils


def _parse():
    if "--" not in sys.argv:
        print("[seed_humanoid] missing -- separator")
        sys.exit(2)
    args = sys.argv[sys.argv.index("--") + 1:]
    p = argparse.ArgumentParser()
    p.add_argument("--out",          required=True)
    p.add_argument("--character-id", required=True)
    p.add_argument("--color-r",      type=float, default=0.55)
    p.add_argument("--color-g",      type=float, default=0.55)
    p.add_argument("--color-b",      type=float, default=0.65)
    p.add_argument("--height",       type=float, default=1.8)  # metres
    return p.parse_args(args)


def _enable_rigify():
    """Rigify ships with Blender; just needs to be enabled."""
    try:
        addon_utils.enable("rigify", default_set=True, persistent=True)
    except Exception as ex:
        print(f"[seed_humanoid] FATAL: cannot enable Rigify: {ex}")
        sys.exit(3)


def _clear_scene():
    bpy.ops.wm.read_homefile(use_empty=True)


def _add_primitive_humanoid(character_id: str, height: float):
    """Build a stick-figure humanoid from Blender primitives."""
    # Approximate human body fractions (Vitruvian-ish).
    head_r   = 0.11 * height
    torso_h  = 0.32 * height
    torso_w  = 0.18 * height
    torso_d  = 0.10 * height
    arm_len  = 0.20 * height
    leg_len  = 0.24 * height
    limb_r   = 0.045 * height
    hand_r   = 0.05 * height
    foot_l   = 0.10 * height

    # Hip is at z = leg_len * 2 (two segments per leg) above ground.
    hip_z   = leg_len * 2.0
    torso_z = hip_z + torso_h * 0.5
    head_z  = hip_z + torso_h + head_r * 1.1

    pieces = []

    # Torso (cube)
    bpy.ops.mesh.primitive_cube_add(location=(0, 0, torso_z))
    torso = bpy.context.active_object
    torso.scale = (torso_w * 0.5, torso_d * 0.5, torso_h * 0.5)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    pieces.append(torso)

    # Head (uv sphere)
    bpy.ops.mesh.primitive_uv_sphere_add(location=(0, 0, head_z), radius=head_r)
    pieces.append(bpy.context.active_object)

    # Limbs as cylinders along the Z axis, then rotated/translated.
    def _cyl(loc, length, radius, name):
        bpy.ops.mesh.primitive_cylinder_add(location=loc, radius=radius, depth=length, vertices=12)
        o = bpy.context.active_object
        o.name = name
        return o

    # Upper arms (left/right): from shoulder down
    shoulder_y = torso_w * 0.55
    shoulder_z = hip_z + torso_h * 0.92
    for sign, side in ((1, "L"), (-1, "R")):
        # upper arm
        u = _cyl((sign * shoulder_y, 0, shoulder_z - arm_len * 0.5), arm_len, limb_r, f"upper_arm_{side}")
        pieces.append(u)
        # forearm
        f = _cyl((sign * shoulder_y, 0, shoulder_z - arm_len - arm_len * 0.5), arm_len, limb_r, f"forearm_{side}")
        pieces.append(f)
        # hand
        bpy.ops.mesh.primitive_cube_add(location=(sign * shoulder_y, 0, shoulder_z - arm_len * 2 - hand_r))
        h = bpy.context.active_object
        h.scale = (hand_r, hand_r, hand_r)
        bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
        pieces.append(h)

    # Legs
    hip_y = torso_w * 0.22
    for sign, side in ((1, "L"), (-1, "R")):
        thigh = _cyl((sign * hip_y, 0, hip_z - leg_len * 0.5), leg_len, limb_r * 1.1, f"thigh_{side}")
        pieces.append(thigh)
        shin = _cyl((sign * hip_y, 0, hip_z - leg_len - leg_len * 0.5), leg_len, limb_r, f"shin_{side}")
        pieces.append(shin)
        # foot (flat box pointing +Y)
        bpy.ops.mesh.primitive_cube_add(location=(sign * hip_y, foot_l * 0.4, leg_len * 0.05))
        ft = bpy.context.active_object
        ft.scale = (limb_r * 1.2, foot_l * 0.5, limb_r * 0.6)
        bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
        pieces.append(ft)

    # Join all pieces into one mesh.
    bpy.ops.object.select_all(action="DESELECT")
    for o in pieces:
        o.select_set(True)
    bpy.context.view_layer.objects.active = pieces[0]
    bpy.ops.object.join()
    body = bpy.context.active_object
    body.name = f"{character_id}_body"
    return body


def _apply_material(mesh_obj, rgb):
    mat = bpy.data.materials.new(name=f"{mesh_obj.name}_mat")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf is not None:
        bsdf.inputs["Base Color"].default_value = (rgb[0], rgb[1], rgb[2], 1.0)
        # Roughness slot index varies by Blender version; set by name when present.
        if "Roughness" in bsdf.inputs:
            bsdf.inputs["Roughness"].default_value = 0.6
    if mesh_obj.data.materials:
        mesh_obj.data.materials[0] = mat
    else:
        mesh_obj.data.materials.append(mat)


def _add_rigify_metarig(character_id: str, height: float):
    """Add the built-in Rigify human metarig and scale to the body height."""
    bpy.ops.object.select_all(action="DESELECT")
    bpy.ops.object.armature_human_metarig_add()
    metarig = bpy.context.active_object
    metarig.name = f"{character_id}_metarig"
    # Default metarig is ~1.85 m tall; scale to the requested height.
    s = height / 1.85
    metarig.scale = (s, s, s)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return metarig


def _generate_rig(metarig):
    """Rigify generate → produces the deformation/control rig."""
    bpy.context.view_layer.objects.active = metarig
    metarig.select_set(True)
    try:
        bpy.ops.pose.rigify_generate()
    except Exception as ex:
        print(f"[seed_humanoid] WARN: rigify_generate failed ({ex}); falling back to metarig as deform rig.")
        return metarig
    rig = bpy.context.active_object
    return rig


def _parent_with_auto_weights(mesh_obj, rig_obj):
    bpy.ops.object.select_all(action="DESELECT")
    mesh_obj.select_set(True)
    rig_obj.select_set(True)
    bpy.context.view_layer.objects.active = rig_obj
    try:
        bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    except Exception as ex:
        print(f"[seed_humanoid] WARN: ARMATURE_AUTO parenting failed ({ex}); using ARMATURE_NAME instead.")
        bpy.ops.object.parent_set(type="ARMATURE_NAME")


def main():
    args = _parse()
    out_path = os.path.abspath(args.out)
    os.makedirs(os.path.dirname(out_path), exist_ok=True)

    _enable_rigify()
    _clear_scene()

    body = _add_primitive_humanoid(args.character_id, args.height)
    _apply_material(body, (args.color_r, args.color_g, args.color_b))

    metarig = _add_rigify_metarig(args.character_id, args.height)
    rig = _generate_rig(metarig)
    rig.name = f"{args.character_id}_rig"

    _parent_with_auto_weights(body, rig)

    # Save.
    bpy.ops.wm.save_as_mainfile(filepath=out_path, copy=False)
    print(f"[seed_humanoid] OK character={args.character_id} -> {out_path}")


if __name__ == "__main__":
    main()
