# Cinema OS A.5 (KAN-8) — bake an animated blend to mp4 (EEVEE preview).
#
# Run inside Blender:
#   blender -b --python bake_mp4.py -- --in foo.blend --out foo.mp4
#                                      --start 1 --end 120
#                                      --width 1920 --height 1080 --fps 24
#
# Used by /rig/bake-mp4 to give the operator a cheap visual confirmation that
# a rig+animation is working before plugging it into the full BlenderAutoDirected
# render pipeline.

import os
import sys
import argparse
import bpy


def _parse():
    if "--" not in sys.argv:
        sys.exit(2)
    args = sys.argv[sys.argv.index("--") + 1:]
    p = argparse.ArgumentParser()
    p.add_argument("--in",  dest="inp", required=True)
    p.add_argument("--out",                required=True)
    p.add_argument("--start", type=int,    default=1)
    p.add_argument("--end",   type=int,    default=120)
    p.add_argument("--width", type=int,    default=1920)
    p.add_argument("--height", type=int,   default=1080)
    p.add_argument("--fps",   type=int,    default=24)
    return p.parse_args(args)


def ensure_camera():
    if any(o.type == "CAMERA" for o in bpy.context.scene.objects):
        return
    bpy.ops.object.camera_add(location=(0, -3.5, 1.6), rotation=(1.4, 0, 0))
    bpy.context.scene.camera = bpy.context.object


def ensure_light():
    if any(o.type == "LIGHT" for o in bpy.context.scene.objects):
        return
    bpy.ops.object.light_add(type="SUN", location=(2, -2, 5))


def main():
    args = _parse()
    bpy.ops.wm.open_mainfile(filepath=args.inp)
    scene = bpy.context.scene

    scene.frame_start = args.start
    scene.frame_end   = args.end
    scene.render.fps  = args.fps
    scene.render.resolution_x = args.width
    scene.render.resolution_y = args.height
    scene.render.resolution_percentage = 100

    # FFmpeg + H.264.
    scene.render.image_settings.file_format = "FFMPEG"
    scene.render.ffmpeg.format = "MPEG4"
    scene.render.ffmpeg.codec = "H264"
    scene.render.ffmpeg.constant_rate_factor = "MEDIUM"
    scene.render.ffmpeg.audio_codec = "NONE"

    # Use BLENDER_EEVEE_NEXT on Blender 4.2 (cheap, fast); fall back if absent.
    for engine in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE", "BLENDER_WORKBENCH"):
        try:
            scene.render.engine = engine
            break
        except TypeError:
            continue

    ensure_camera()
    ensure_light()

    os.makedirs(os.path.dirname(args.out), exist_ok=True)
    scene.render.filepath = args.out

    print(f"[bake_mp4] rendering {args.start}..{args.end} -> {args.out}")
    bpy.ops.render.render(animation=True)
    print("[bake_mp4] done.")


if __name__ == "__main__":
    main()
