"""
Cinema OS A.7 (KAN-13) — Blender viseme + blink baker.

Given a rigged.blend (Auto-Rig Pro armature with face bones + facial shape
keys following the ARP Smart-detect convention), an audio reference, and a
Rhubarb visemes JSON, produce an .blend with a baked face action that:

  1. Drives the JAW bone Z-rotation from each viseme cue (open/close).
  2. Drives standard mouth shape keys when present:
        Rhubarb 'A' (closed) -> mouth_close            = 1.0
        Rhubarb 'B'           -> ee / smile_close      (slight stretch)
        Rhubarb 'C'           -> aa  (jaw open mid)
        Rhubarb 'D'           -> aa large
        Rhubarb 'E'           -> oh
        Rhubarb 'F'           -> ow
        Rhubarb 'G'           -> ff (lower lip tuck)
        Rhubarb 'H'           -> rest with slight L
        Rhubarb 'X'           -> rest (silence)
     We probe shape keys by fuzzy name match; if a target key is missing
     we silently skip it — the jaw bone alone still drives readable lip
     motion against the audio.
  3. Adds procedural eye blinks: 1 blink every 3-5 s, 5-frame closure.
  4. Adds subtle head-bob (HEAD bone ±2° Y-rotation, sine 0.6 Hz).
  5. Saves to --out path.

Usage (called by RiggingService /rig/apply-visemes):
  blender -b --python apply_visemes.py -- \
      --rig <rigged.blend> --out <out.blend> --audio <wav> \
      --visemes <cues.json> --duration <sec> --fps 24 \
      --character-id <id>
"""
from __future__ import annotations

import argparse
import json
import math
import random
import sys
from pathlib import Path

import bpy  # type: ignore  (provided by Blender's embedded interpreter)


# ── Viseme -> shape-key fuzzy targets (Rhubarb Hannah set) ────────────────
VISEME_KEY_TARGETS = {
    "A": ["mouth_close", "M_close", "lipsClose", "lip_pressed"],
    "B": ["ee", "smile_close", "stretch", "lipsStretch"],
    "C": ["aa_small", "ah", "jaw_open_small"],
    "D": ["aa", "aa_large", "jaw_open", "open"],
    "E": ["oh", "o", "lipsRound"],
    "F": ["ow", "u", "lipsPucker"],
    "G": ["ff", "fv", "lipBite", "lower_lip_in"],
    "H": ["L", "tongue_l", "ll"],
    "X": [],  # rest
}

JAW_OPEN_BY_VIS = {
    "A": 0.00, "B": 0.05, "C": 0.20, "D": 0.40,
    "E": 0.30, "F": 0.32, "G": 0.10, "H": 0.18, "X": 0.00,
}


def _parse_args() -> argparse.Namespace:
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ap = argparse.ArgumentParser()
    ap.add_argument("--rig",       required=True)
    ap.add_argument("--out",       required=True)
    ap.add_argument("--audio",     required=True)
    ap.add_argument("--visemes",   required=True)
    ap.add_argument("--duration",  type=float, required=True)
    ap.add_argument("--fps",       type=int, default=24)
    ap.add_argument("--character-id", required=True)
    return ap.parse_args(argv)


def _find_armature() -> bpy.types.Object:
    for obj in bpy.data.objects:
        if obj.type == "ARMATURE":
            return obj
    raise RuntimeError("No armature in rig blend.")


def _find_jaw_bone(arm: bpy.types.Object) -> str | None:
    candidates = ["jaw", "Jaw", "c_jaw", "c_jaw.x", "DEF-jaw", "ARP_jaw"]
    for c in candidates:
        if c in arm.pose.bones:
            return c
    # Fuzzy fallback.
    for pb in arm.pose.bones:
        if "jaw" in pb.name.lower():
            return pb.name
    return None


def _find_head_bone(arm: bpy.types.Object) -> str | None:
    for c in ["head", "Head", "c_head", "c_head.x", "DEF-spine.006"]:
        if c in arm.pose.bones:
            return c
    for pb in arm.pose.bones:
        if "head" in pb.name.lower():
            return pb.name
    return None


def _find_face_mesh_with_shape_keys() -> bpy.types.Object | None:
    best = None
    best_count = 0
    for obj in bpy.data.objects:
        if obj.type != "MESH" or not obj.data.shape_keys:
            continue
        n = len(obj.data.shape_keys.key_blocks)
        if n > best_count:
            best, best_count = obj, n
    return best


def _resolve_shape_key(mesh: bpy.types.Object, candidates: list[str]) -> str | None:
    if not mesh or not mesh.data.shape_keys:
        return None
    keys = mesh.data.shape_keys.key_blocks
    lc_index = {k.name.lower(): k.name for k in keys}
    for c in candidates:
        if c.lower() in lc_index:
            return lc_index[c.lower()]
    # Substring fallback.
    for c in candidates:
        for kn in lc_index:
            if c.lower() in kn:
                return lc_index[kn]
    return None


def _set_keyframe_shape(mesh: bpy.types.Object, key_name: str, value: float, frame: int) -> None:
    kb = mesh.data.shape_keys.key_blocks[key_name]
    kb.value = value
    kb.keyframe_insert(data_path="value", frame=frame)


def _bezier_smooth(points: list[tuple[int, float]], mesh: bpy.types.Object, key_name: str) -> None:
    """Insert keyframes at every (frame,value) point; Blender lerps in between."""
    for f, v in points:
        _set_keyframe_shape(mesh, key_name, max(0.0, min(1.0, v)), f)


def main() -> int:
    a = _parse_args()
    rig_path = Path(a.rig)
    out_path = Path(a.out)
    visemes  = json.loads(Path(a.visemes).read_text(encoding="utf-8"))

    bpy.ops.wm.open_mainfile(filepath=str(rig_path))

    arm = _find_armature()
    jaw_bone  = _find_jaw_bone(arm)
    head_bone = _find_head_bone(arm)
    face_mesh = _find_face_mesh_with_shape_keys()

    print(f"[apply_visemes] rig={rig_path.name}  jaw={jaw_bone}  head={head_bone}  "
          f"face_mesh={face_mesh.name if face_mesh else None}  visemes={len(visemes)}")

    fps = a.fps
    scn = bpy.context.scene
    scn.render.fps = fps
    scn.frame_start = 1
    scn.frame_end   = max(2, int(round(a.duration * fps)) + 4)

    # ── 1. Load audio onto the sequence editor (so the bake video can use it). ──
    if not scn.sequence_editor:
        scn.sequence_editor_create()
    try:
        scn.sequence_editor.sequences.new_sound(
            name="dialogue", filepath=str(a.audio), channel=1, frame_start=1)
    except Exception as ex:
        print(f"[apply_visemes] sound strip failed (non-fatal): {ex}")

    bpy.context.view_layer.objects.active = arm
    arm.select_set(True)
    bpy.ops.object.mode_set(mode="POSE")

    # ── 2. Jaw bone keyframes from visemes ──
    if jaw_bone:
        pb = arm.pose.bones[jaw_bone]
        # Reset frame 1.
        pb.rotation_mode = "XYZ"
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.keyframe_insert(data_path="rotation_euler", frame=1)
        for cue in visemes:
            mid = (cue["start"] + cue["end"]) / 2.0
            f = max(1, int(round(mid * fps)))
            open_amt = JAW_OPEN_BY_VIS.get(cue["value"], 0.0)
            # Negative X rotation = jaw drops (Blender ARP convention).
            pb.rotation_euler = (-open_amt * 0.45, 0.0, 0.0)
            pb.keyframe_insert(data_path="rotation_euler", frame=f)
        # Close at end.
        pb.rotation_euler = (0.0, 0.0, 0.0)
        pb.keyframe_insert(data_path="rotation_euler", frame=scn.frame_end)

    # ── 3. Shape-key keyframes ──
    if face_mesh:
        # Resolve key names once.
        resolved = {}
        for v_letter, candidates in VISEME_KEY_TARGETS.items():
            if not candidates:
                continue
            kn = _resolve_shape_key(face_mesh, candidates)
            if kn:
                resolved[v_letter] = kn
        print(f"[apply_visemes] shape keys resolved: {resolved}")

        # Build per-key timeline as (frame, value) points; default 0 between cues.
        # We snap to mid-cue frames and insert 0-value keyframes one frame
        # before each cue start to enforce sharp shape transitions.
        for v_letter, key_name in resolved.items():
            points = [(1, 0.0)]
            for cue in visemes:
                if cue["value"] != v_letter:
                    continue
                f0 = max(1, int(round(cue["start"] * fps)))
                fm = max(1, int(round((cue["start"] + cue["end"]) / 2.0 * fps)))
                f1 = max(1, int(round(cue["end"]   * fps)))
                points.append((max(1, f0 - 1), 0.0))
                points.append((fm, 1.0))
                points.append((f1 + 1, 0.0))
            points.append((scn.frame_end, 0.0))
            _bezier_smooth(points, face_mesh, key_name)

    # ── 4. Eye blinks (procedural, 1 every 3-5 s) ──
    blink_key = None
    if face_mesh:
        blink_key = _resolve_shape_key(face_mesh, ["blink", "eyes_close", "eyeBlinkBoth", "eye_close"])
    if blink_key:
        rng = random.Random(hash(a.character_id))
        t = rng.uniform(1.0, 2.5)
        while t < a.duration - 0.3:
            f0 = int(round(t * fps))
            _set_keyframe_shape(face_mesh, blink_key, 0.0, max(1, f0 - 2))
            _set_keyframe_shape(face_mesh, blink_key, 1.0, f0)
            _set_keyframe_shape(face_mesh, blink_key, 0.0, f0 + 3)
            t += rng.uniform(3.0, 5.0)
    elif jaw_bone:
        # No shape-key blink — leave a comment in the action name.
        print("[apply_visemes] no blink shape key; skipping procedural blink.")

    # ── 5. Subtle head bob (sine ±2° Y-rotation @ 0.6 Hz) ──
    if head_bone:
        pb = arm.pose.bones[head_bone]
        pb.rotation_mode = "XYZ"
        for f in range(1, scn.frame_end + 1, 2):
            t = (f - 1) / fps
            pb.rotation_euler = (0.0, math.radians(2.0) * math.sin(2 * math.pi * 0.6 * t), 0.0)
            pb.keyframe_insert(data_path="rotation_euler", frame=f)

    bpy.ops.object.mode_set(mode="OBJECT")

    # ── 6. Name the action and save ──
    if arm.animation_data and arm.animation_data.action:
        arm.animation_data.action.name = f"{a.character_id}_lipsync"

    out_path.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(out_path), check_existing=False)
    print(f"[apply_visemes] saved -> {out_path}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
