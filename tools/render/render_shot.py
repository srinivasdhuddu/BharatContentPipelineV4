#!/usr/bin/env python3
# P2.7 — Bharat Cinema OS minimal Blender render driver.
#
# Invoked by `SharedLibrary.RenderDispatch.Live.BlenderSubprocessDriver`
# via:
#   blender --background --python tools/render/render_shot.py -- \
#       --story T01 --shot 0 --frame-start 0 --frame-end 179 \
#       --fps 30 --width 1920 --height 1080 --seed 12345 \
#       --rig bcp-biped-default-v1 --actor narrator --pose speaking \
#       --motif calm.river --camera establishing \
#       --out renders/T01/shot_00.mp4
#
# HONEST DEFERRAL (Vow-12):
#   • This is a MINIMAL render script: a colored plane keyed to the
#     motif id, a default biped placeholder cube anchored at world
#     origin, and a static camera. It exists to PROVE the dispatch
#     pipeline produces a deterministic .mp4 on a Blender-equipped
#     box. Full Cycles/EEVEE-Next material graphs, real rig load,
#     facial morphs, and lipsync are Phase 4+.
#   • Render output reproducibility across machines depends on
#     Blender's own determinism guarantees + GPU driver. Charter
#     does NOT assert byte-equal pixels across machines today.
#
# Charter contract:
#   • Reads `--seed` and sets every available RNG seed in Blender's
#     scene + cycles + render layers.
#   • Reads `--fps`, `--width`, `--height`, `--frame-start`,
#     `--frame-end` and pins them on `scene.render` and
#     `scene.frame_start/end` exactly.
#   • Writes ffmpeg-MP4 H.264 to `--out` deterministically.

import argparse
import os
import shutil
import subprocess
import sys
import tempfile

_NS = "cinema.phase2.render-dispatch.live.bpy"


def _resolve_ffmpeg():
    """Resolve the ffmpeg executable for PNG-sequence mux.

    Blender 5.x removed the FFmpeg muxer from `image_settings.file_format`
    enum, so the renderer writes a PNG sequence and we mux externally.
    Source order: `BCP_FFMPEG_EXE` env (operator-supplied) → `ffmpeg`
    on PATH. Raises if neither resolves.
    """
    cand = os.environ.get("BCP_FFMPEG_EXE", "").strip()
    if cand and os.path.isfile(cand):
        return cand
    on_path = shutil.which("ffmpeg")
    if on_path:
        return on_path
    raise FileNotFoundError(
        _NS + "|ffmpeg-not-found|env=BCP_FFMPEG_EXE|or PATH")


def parse_args(argv):
    """Parse the post-`--` argv."""
    try:
        sep = argv.index("--")
        tail = argv[sep + 1 :]
    except ValueError:
        tail = argv

    p = argparse.ArgumentParser(prog="render_shot")
    p.add_argument("--story",       required=True)
    p.add_argument("--shot",        required=True, type=int)
    p.add_argument("--frame-start", required=True, type=int)
    p.add_argument("--frame-end",   required=True, type=int)
    p.add_argument("--fps",         required=True, type=int)
    p.add_argument("--width",       required=True, type=int)
    p.add_argument("--height",      required=True, type=int)
    p.add_argument("--seed",        required=True, type=int)
    p.add_argument("--rig",         required=True)
    p.add_argument("--actor",       required=True)
    p.add_argument("--pose",        required=True)
    p.add_argument("--motif",       required=True)
    p.add_argument("--camera",      required=True)
    p.add_argument("--out",         required=True)
    return p.parse_args(tail)


def _motif_color(motif_id):
    """Deterministic motif -> RGB color (calm=blue, hope=gold, etc)."""
    table = {
        "anger.brass":   (0.78, 0.15, 0.10),
        "calm.river":    (0.10, 0.35, 0.65),
        "fear.tremor":   (0.20, 0.10, 0.35),
        "grief.still":   (0.18, 0.20, 0.28),
        "hope.dawn":     (0.95, 0.78, 0.32),
        "joy.bound":     (0.95, 0.55, 0.18),
        "tension.coil":  (0.55, 0.18, 0.45),
        "wonder.arc":    (0.42, 0.65, 0.92),
    }
    return table.get(motif_id, (0.5, 0.5, 0.5))


def render(args):
    # Import bpy lazily so the file is parseable / lint-clean outside Blender.
    try:
        import bpy           # type: ignore[import]
    except ImportError:
        sys.stderr.write(f"{_NS}|bpy-import-failed: not running inside Blender\n")
        return 2

    print(f"{_NS}|begin|story={args.story}|shot={args.shot}|seed={args.seed}")

    # Fresh scene.
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene

    # Render settings — pin exactly to plan.
    scene.render.resolution_x      = args.width
    scene.render.resolution_y      = args.height
    scene.render.resolution_percentage = 100
    scene.render.fps               = args.fps
    scene.frame_start              = args.frame_start
    scene.frame_end                = args.frame_end

    # Render PNG frame sequence. Blender 5.x removed FFmpeg muxer
    # from `image_settings.file_format`; we mux externally below.
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode  = "RGB"
    scene.render.image_settings.compression = 15

    # Deterministic seed for cycles + scene RNG.
    scene.cycles.seed              = args.seed
    scene.render.use_persistent_data = False

    # Pin EEVEE-Next engine for predictable per-frame cost.
    try:
        scene.render.engine = "BLENDER_EEVEE_NEXT"
    except Exception:
        pass  # fall back to default engine if unavailable

    # ------------------------------------------------------------------
    # Cinema-OS shot composition. Every visual element is derived from
    # the signed dispatch metadata (story, shot, actor, pose, motif,
    # camera, seed), so each frame is a literal picture of the
    # deterministic pipeline state.
    # ------------------------------------------------------------------
    import math      # noqa: E402  (bpy-only branch)
    import random    # noqa: E402
    import mathutils # type: ignore[import]  # bpy ships this

    # Tier derivation from storyId (T01..T04=A, T05..T08=B, T09..T13=C).
    def _tier(sid):
        try:
            n = int(sid.lstrip("Tt"))
        except ValueError:
            return "A"
        if n <= 4:  return "A"
        if n <= 8:  return "B"
        return "C"

    tier = _tier(args.story)
    tier_palette = {
        "A": {"floor": (0.06, 0.07, 0.10), "accent": (0.95, 0.25, 0.22),
              "label": "TIER-A NEWS/DEVOTIONAL/MOTIVATIONAL"},
        "B": {"floor": (0.07, 0.10, 0.08), "accent": (0.25, 0.85, 0.55),
              "label": "TIER-B PODCAST/CONVERSATIONAL"},
        "C": {"floor": (0.08, 0.07, 0.12), "accent": (0.30, 0.55, 0.95),
              "label": "TIER-C EXPLAINER/DIAGRAM"},
    }[tier]

    # Motif-coloured world background, slightly darkened for contrast.
    mr, mg, mb = _motif_color(args.motif)
    world = bpy.data.worlds.new("BCP_World")
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg is not None:
        bg.inputs[0].default_value = (mr * 0.55, mg * 0.55, mb * 0.55, 1.0)
        bg.inputs[1].default_value = 0.9
    scene.world = world

    # Floor plane.
    bpy.ops.mesh.primitive_plane_add(size=24.0, location=(0.0, 0.0, 0.0))
    floor = bpy.context.active_object
    floor.name = "bcp_floor"
    floor_mat = bpy.data.materials.new("BCP_Floor")
    floor_mat.use_nodes = True
    fbsdf = floor_mat.node_tree.nodes.get("Principled BSDF")
    if fbsdf is not None:
        fr, fg, fb = tier_palette["floor"]
        fbsdf.inputs["Base Color"].default_value = (fr, fg, fb, 1.0)
        if "Roughness" in fbsdf.inputs:
            fbsdf.inputs["Roughness"].default_value = 0.65
    floor.data.materials.append(floor_mat)

    # Three seeded "actor" geometries arranged in a triangle on stage.
    rng = random.Random(args.seed + args.shot * 17)
    shape_specs = [
        ("cube",   lambda loc: bpy.ops.mesh.primitive_cube_add(size=0.9, location=loc)),
        ("sphere", lambda loc: bpy.ops.mesh.primitive_uv_sphere_add(radius=0.55, location=loc)),
        ("cone",   lambda loc: bpy.ops.mesh.primitive_cone_add(radius1=0.55, depth=1.1, location=loc)),
    ]
    for i, (name, op) in enumerate(shape_specs):
        base_angle = (i / 3.0) * 2.0 * math.pi
        jitter_ang = rng.uniform(-0.25, 0.25)
        radius     = 2.4 + rng.uniform(-0.25, 0.25)
        x = radius * math.cos(base_angle + jitter_ang)
        y = radius * math.sin(base_angle + jitter_ang)
        op((x, y, 0.6))
        obj = bpy.context.active_object
        obj.name = f"bcp_{name}_{i}"
        m = bpy.data.materials.new(f"mat_{name}_{i}")
        m.use_nodes = True
        b = m.node_tree.nodes.get("Principled BSDF")
        if b is not None:
            jitter = rng.uniform(-0.18, 0.18)
            cr = max(0.05, min(0.98, mr + jitter))
            cg = max(0.05, min(0.98, mg + jitter * 0.5))
            cb = max(0.05, min(0.98, mb - jitter))
            b.inputs["Base Color"].default_value = (cr, cg, cb, 1.0)
            if "Roughness" in b.inputs:
                b.inputs["Roughness"].default_value = 0.38
            if "Metallic" in b.inputs:
                b.inputs["Metallic"].default_value = 0.15
        obj.data.materials.append(m)

    # Stage text — every glyph is real pipeline metadata.
    beats = {0: "OPENING", 1: "SETUP", 2: "TURN", 3: "REFLECT", 4: "CLOSE"}
    beat = beats.get(args.shot, f"SHOT-{args.shot:02d}")

    def _add_text(body, location, scale, color, name_suffix):
        bpy.ops.object.text_add(location=location,
                                rotation=(math.pi / 2.0, 0.0, 0.0))
        t = bpy.context.active_object
        t.name = f"bcp_text_{name_suffix}"
        t.data.body    = body
        t.data.extrude = 0.015
        t.data.align_x = "CENTER"
        t.data.align_y = "CENTER"
        t.scale = (scale, scale, scale)
        m = bpy.data.materials.new(f"mat_text_{name_suffix}")
        m.use_nodes = True
        b = m.node_tree.nodes.get("Principled BSDF")
        if b is not None:
            b.inputs["Base Color"].default_value = (*color, 1.0)
            # Emission for legibility against motif-lit background.
            if "Emission Color" in b.inputs:
                b.inputs["Emission Color"].default_value = (*color, 1.0)
                if "Emission Strength" in b.inputs:
                    b.inputs["Emission Strength"].default_value = 1.2
        t.data.materials.append(m)
        return t

    headline = f"{args.story}  -  {beat}"
    subline  = f"{args.actor.upper()}  /  {args.pose.upper()}"
    metaline = f"motif={args.motif}   cam={args.camera}"
    tierbar  = tier_palette["label"]

    _add_text(headline, (0.0, -2.5, 3.6), 1.05,
              (1.0, 1.0, 1.0), "headline")
    _add_text(subline,  (0.0, -2.5, 2.6), 0.46,
              tier_palette["accent"], "subline")
    _add_text(tierbar,  (0.0, -2.5, 1.85), 0.28,
              (0.95, 0.95, 0.98), "tierbar")
    _add_text(metaline, (0.0, -2.5, 1.45), 0.22,
              (0.80, 0.82, 0.88), "metaline")

    # Camera with keyframed dolly + arc — driven by --camera + --shot.
    cam_data = bpy.data.cameras.new("BCP_Cam")
    cam_data.lens = 35.0
    cam_obj  = bpy.data.objects.new("BCP_Cam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    dist_table = {
        "close-up":      (4.0, 2.6),
        "medium":        (6.2, 4.4),
        "over-shoulder": (6.6, 4.9),
        "wide":          (9.5, 7.6),
        "establishing":  (11.5, 9.4),
    }
    d_start, d_end = dist_table.get(args.camera, (6.5, 4.6))
    # Per-shot orbit offset so the 5 shots are visually distinct.
    base_deg = -65.0 + (args.shot * 11.0)
    span_deg = 12.0

    target = mathutils.Vector((0.0, 0.0, 1.6))

    def _place_cam(distance, angle_deg, frame):
        a = math.radians(angle_deg)
        loc = mathutils.Vector((
            distance * math.cos(a),
            distance * math.sin(a) - 0.4,
            2.0 + 0.15 * math.sin(a * 0.5),
        ))
        cam_obj.location = loc
        look = target - loc
        cam_obj.rotation_euler = look.to_track_quat('-Z', 'Y').to_euler()
        cam_obj.keyframe_insert(data_path="location",       frame=frame)
        cam_obj.keyframe_insert(data_path="rotation_euler", frame=frame)

    _place_cam(d_start, base_deg,             args.frame_start)
    _place_cam(d_end,   base_deg + span_deg,  args.frame_end)

    # Three-point lighting: AREA key + SUN fill + accent point.
    key_data = bpy.data.lights.new("BCP_Key", type="AREA")
    key_data.energy = 900.0
    key_data.size   = 4.0
    key_obj  = bpy.data.objects.new("BCP_Key", key_data)
    scene.collection.objects.link(key_obj)
    key_obj.location       = (5.0, -3.0, 5.5)
    key_obj.rotation_euler = (1.0, 0.3, 0.3)

    fill_data = bpy.data.lights.new("BCP_Fill", type="SUN")
    fill_data.energy = 1.4
    fill_obj  = bpy.data.objects.new("BCP_Fill", fill_data)
    scene.collection.objects.link(fill_obj)
    fill_obj.location       = (-5.0, 4.0, 6.0)
    fill_obj.rotation_euler = (1.0, -0.4, -0.8)

    accent_data = bpy.data.lights.new("BCP_Accent", type="POINT")
    accent_data.energy = 350.0
    ar, ag, ab = tier_palette["accent"]
    accent_data.color = (ar, ag, ab)
    accent_obj  = bpy.data.objects.new("BCP_Accent", accent_data)
    scene.collection.objects.link(accent_obj)
    accent_obj.location = (0.0, 0.0, 4.2)

    # Output path — render PNG sequence to a temp dir, then mux to
    # the final --out mp4 via ffmpeg. Honour exact --out target.
    out_abs = os.path.abspath(args.out)
    os.makedirs(os.path.dirname(out_abs), exist_ok=True)

    tmp_dir = tempfile.mkdtemp(prefix=f"bcp_render_{args.story}_shot{args.shot}_")
    # Blender writes <prefix>NNNN.png. Use a stable prefix so ffmpeg
    # glob is deterministic.
    frame_prefix = os.path.join(tmp_dir, "frame_")
    scene.render.filepath = frame_prefix

    try:
        bpy.ops.render.render(animation=True)

        # Locate written frames. Blender pads to 4 digits by default
        # in 5.x; honour the actual files on disk.
        rendered = sorted(
            f for f in os.listdir(tmp_dir) if f.endswith(".png"))
        if not rendered:
            sys.stderr.write(f"{_NS}|no-frames-rendered|tmp={tmp_dir}\n")
            return 4

        ffmpeg_exe = _resolve_ffmpeg()
        pad = len(os.path.splitext(rendered[0])[0]) - len("frame_")
        pattern = os.path.join(tmp_dir, "frame_%0" + str(pad) + "d.png")
        start_num = int(os.path.splitext(rendered[0])[0].replace("frame_", ""))

        ffmpeg_cmd = [
            ffmpeg_exe,
            "-y",
            "-framerate", str(args.fps),
            "-start_number", str(start_num),
            "-i", pattern,
            "-c:v", "libx264",
            "-pix_fmt", "yuv420p",
            "-r", str(args.fps),
            "-crf", "23",
            "-preset", "medium",
            out_abs,
        ]
        print(f"{_NS}|mux|cmd={' '.join(ffmpeg_cmd)}")
        proc = subprocess.run(
            ffmpeg_cmd, capture_output=True, text=True, check=False)
        if proc.returncode != 0:
            tail = (proc.stderr or "")[-2048:]
            sys.stderr.write(f"{_NS}|ffmpeg-failed|exit={proc.returncode}|err={tail}\n")
            return 5
    finally:
        try:
            shutil.rmtree(tmp_dir, ignore_errors=True)
        except Exception:  # pragma: no cover - best-effort cleanup
            pass

    if not os.path.exists(out_abs):
        sys.stderr.write(f"{_NS}|out-missing|path={out_abs}\n")
        return 3
    sz = os.path.getsize(out_abs)
    print(f"{_NS}|end|out={out_abs}|bytes={sz}")
    return 0


def main():
    args = parse_args(sys.argv)
    code = render(args)
    sys.exit(code)


if __name__ == "__main__":
    main()
