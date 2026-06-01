# Cinema OS A.5 (KAN-8) — Mixamo retarget via Auto-Rig Pro Remap.
#
# Run inside Blender:
#   blender -b --python retarget.py -- --rig path.rigged.blend
#                                      --anim path.mixamo.fbx
#                                      --out path.{animId}.blend
#                                      --animation-id idle
#
# Flow (real ARP Remap):
#   1. Open the rigged .blend.
#   2. Append the Mixamo FBX as a Source armature.
#   3. ARP build_bones_list -> auto_scale -> retarget -> bake to ARP rig.
#   4. Save as <out>.blend with the action on the ARP armature.

import os
import sys
import argparse
import bpy
import addon_utils


def _parse():
    if "--" not in sys.argv:
        sys.exit(2)
    args = sys.argv[sys.argv.index("--") + 1:]
    p = argparse.ArgumentParser()
    p.add_argument("--rig",  required=True)
    p.add_argument("--anim", required=True)
    p.add_argument("--out",  required=True)
    p.add_argument("--animation-id", required=True)
    return p.parse_args(args)


def ensure_arp():
    for mod in ("auto_rig_pro-master", "rig_tools"):
        try:
            ok, _ = addon_utils.check(mod)
        except Exception:
            ok = False
        if not ok:
            try:
                addon_utils.enable(mod, default_set=True, persistent=True)
            except Exception as ex:
                print(f"[retarget] cannot enable {mod}: {ex}")


def find_armature(name_hint: str = ""):
    cand = [o for o in bpy.context.scene.objects if o.type == "ARMATURE"]
    if name_hint:
        for c in cand:
            if name_hint.lower() in c.name.lower():
                return c
    return cand[0] if cand else None


def main():
    args = _parse()
    print(f"[retarget] rig={args.rig}  anim={args.anim}  out={args.out}  id={args.animation_id}")

    bpy.ops.wm.open_mainfile(filepath=args.rig)
    ensure_arp()
    arp_arm = find_armature("rig")
    if arp_arm is None:
        sys.exit("[retarget] no ARP armature in rig blend.")

    # Append the Mixamo armature.
    pre_objs = set(bpy.context.scene.objects)
    bpy.ops.import_scene.fbx(filepath=args.anim, automatic_bone_orientation=True)
    new_objs = [o for o in bpy.context.scene.objects if o not in pre_objs]
    src_arm = next((o for o in new_objs if o.type == "ARMATURE"), None)
    if src_arm is None:
        sys.exit("[retarget] mixamo fbx contained no armature.")

    src_arm.name = f"src_{args.animation_id}"

    # ARP Remap relies on scene-level "source rig" + "target rig" handles.
    scene = bpy.context.scene
    scene.source_rig = src_arm.name
    scene.target_rig = arp_arm.name

    bpy.ops.object.select_all(action="DESELECT")
    src_arm.select_set(True)
    bpy.context.view_layer.objects.active = src_arm

    # The ARP Remap operator chain (validated against ARP 3.78.x).
    try:
        bpy.ops.arp.build_bones_list()
    except Exception as ex:
        sys.exit(f"[retarget] arp.build_bones_list failed: {ex}")

    try:
        bpy.ops.arp.auto_scale()
    except Exception as ex:
        print(f"[retarget] arp.auto_scale skipped: {ex}")

    try:
        bpy.ops.arp.retarget(frame_start=int(scene.frame_start),
                             frame_end=int(scene.frame_end))
    except Exception as ex:
        sys.exit(f"[retarget] arp.retarget failed: {ex}")

    # Rename the resulting action so multiple anims can coexist on disk.
    if arp_arm.animation_data and arp_arm.animation_data.action:
        arp_arm.animation_data.action.name = f"{args.animation_id}_retargeted"

    # Drop the source armature from the saved file (smaller, cleaner).
    bpy.ops.object.select_all(action="DESELECT")
    src_arm.select_set(True)
    bpy.context.view_layer.objects.active = src_arm
    bpy.ops.object.delete()

    os.makedirs(os.path.dirname(args.out), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=args.out)
    print(f"[retarget] saved {args.out}")


if __name__ == "__main__":
    main()
