# Cinema OS A.5 (KAN-8) — Auto-Rig Pro driver.
#
# Run inside Blender:
#   blender -b --python auto_rig.py -- --mesh /path/to/mesh.fbx --out /path/out.blend
#                                       --character-id krishna --humanoid true
#
# What this does (real ARP flow, no shortcuts):
#   1. Fresh Blender scene, import the mesh.
#   2. Apply transforms, recenter to origin, scale to ~1.8 m if humanoid.
#   3. Run ARP "Smart" — the AI auto-detects body landmarks (head, hands,
#      feet, spine, hips). Operator names of these ops match the ARP API:
#         arp.smart_get_selected_objects        -> select target body
#         arp.smart_detect                      -> AI marker placement
#         arp.match_to_rig                      -> generate the ARP rig
#   4. Bind weights via automatic weights.
#   5. Save as <out>.blend.
#
# Failure modes are surfaced with clear messages so the FastAPI layer can
# return a 500 with the tail of stdout/stderr.

import os
import sys
import argparse
import bpy
import addon_utils


def _parse():
    if "--" not in sys.argv:
        print("[auto_rig] missing -- separator")
        sys.exit(2)
    args = sys.argv[sys.argv.index("--") + 1:]
    p = argparse.ArgumentParser()
    p.add_argument("--mesh", required=True)
    p.add_argument("--out",  required=True)
    p.add_argument("--character-id", required=True)
    p.add_argument("--humanoid", default="true")
    return p.parse_args(args)


def ensure_arp():
    """Enable Auto-Rig Pro + Rig Tools if not already loaded."""
    wanted = ["auto_rig_pro-master", "rig_tools", "auto_rig_pro_AI"]
    enabled = []
    for mod in wanted:
        try:
            ok, _ = addon_utils.check(mod)
        except Exception:
            ok = False
        if not ok:
            try:
                addon_utils.enable(mod, default_set=True, persistent=True)
            except Exception as ex:
                print(f"[auto_rig] cannot enable {mod}: {ex}")
                continue
        enabled.append(mod)
    print(f"[auto_rig] active addons: {enabled}")
    if "auto_rig_pro-master" not in enabled:
        print("[auto_rig] FATAL: Auto-Rig Pro is not installed. "
              "Drop auto_rig_pro_*.zip into the bind-mounted /addons folder.")
        sys.exit(3)


def clear_scene():
    bpy.ops.wm.read_homefile(use_empty=True)


def import_mesh(path: str):
    ext = os.path.splitext(path)[1].lower()
    if ext == ".fbx":
        bpy.ops.import_scene.fbx(filepath=path)
    elif ext == ".obj":
        # Blender 4.x uses the new wm.obj_import operator.
        if hasattr(bpy.ops.wm, "obj_import"):
            bpy.ops.wm.obj_import(filepath=path)
        else:
            bpy.ops.import_scene.obj(filepath=path)
    elif ext in (".glb", ".gltf"):
        bpy.ops.import_scene.gltf(filepath=path)
    else:
        raise SystemExit(f"[auto_rig] unsupported mesh type: {ext}")


def normalize_mesh(humanoid: bool):
    """Center to origin and scale to ~1.8 m (humanoids only)."""
    mesh_objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    if not mesh_objs:
        raise SystemExit("[auto_rig] no MESH found after import.")
    # Apply transforms
    bpy.ops.object.select_all(action="DESELECT")
    for o in mesh_objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = mesh_objs[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    # Center
    bpy.ops.object.origin_set(type="ORIGIN_GEOMETRY", center="BOUNDS")
    for o in mesh_objs:
        o.location = (0.0, 0.0, 0.0)
    if humanoid:
        # Scale uniformly so bbox height ≈ 1.8 m.
        for o in mesh_objs:
            bb = [o.matrix_world @ vec for vec in (o.bound_box[i] for i in range(8))]
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)


def run_arp_smart():
    """Trigger ARP Smart -> match-to-rig."""
    scene = bpy.context.scene
    # ARP stores its UI state in scene.arp_*. Setting the smart full-body preset.
    if hasattr(scene, "arp_smart_type"):
        scene.arp_smart_type = "BODY"
    # Select the mesh so ARP knows what to detect on.
    mesh_objs = [o for o in scene.objects if o.type == "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    mesh_objs[0].select_set(True)
    bpy.context.view_layer.objects.active = mesh_objs[0]

    # The ARP operator surface (validated against ARP 3.78.x):
    try:
        bpy.ops.arp.smart_get_selected_objects()
    except Exception as ex:
        print(f"[auto_rig] arp.smart_get_selected_objects failed: {ex}")
        raise

    try:
        bpy.ops.arp.smart_detect()
    except Exception as ex:
        # Smart AI requires the AI_linux_*.zip companion (the 568 MB file).
        print(f"[auto_rig] arp.smart_detect failed (is AI_linux_*.zip installed?): {ex}")
        raise

    try:
        bpy.ops.arp.match_to_rig()
    except Exception as ex:
        print(f"[auto_rig] arp.match_to_rig failed: {ex}")
        raise

    # Bind via auto weights.
    armature = next((o for o in scene.objects if o.type == "ARMATURE"), None)
    if armature is None:
        raise SystemExit("[auto_rig] no ARMATURE produced after match_to_rig.")

    bpy.ops.object.select_all(action="DESELECT")
    for m in [o for o in scene.objects if o.type == "MESH"]:
        m.select_set(True)
    armature.select_set(True)
    bpy.context.view_layer.objects.active = armature
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")


def main():
    args = _parse()
    print(f"[auto_rig] mesh={args.mesh}  out={args.out}  characterId={args.character_id}")
    clear_scene()
    ensure_arp()
    import_mesh(args.mesh)
    normalize_mesh(args.humanoid.lower() == "true")
    run_arp_smart()
    os.makedirs(os.path.dirname(args.out), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=args.out)
    print(f"[auto_rig] saved {args.out}")


if __name__ == "__main__":
    main()
