# Tier-C · Phase C3 — EEVEE-Next entrypoint, driven via xvfb.
#
# Master P0b uplift (2026-05-11): Blender 5.1 capability injection per
# audit Section 8.10. The five new helpers are imported from the
# sibling _blender51 module so the host-side gate tests can verify
# their shape in one place:
#   _set_vulkan_backend()              -> b51.vulkan      (audit §8.1.1)
#   _warm_eevee_cache()                -> b51.cachewarm   (audit §8.1.1)
#   _apply_aces_pipeline()             -> b51.aces        (audit §8.2)
#   _link_lights_to_hero_collection()  -> b51.lightlink   (audit §8.3.1)
#   render_path_template()             -> b51.pathtpl     (audit §8.8.1)
#
# Invoked by http_app.py inside bharat_blender as:
#     xvfb-run -a blender -b --factory-startup -P render_eevee_xvfb.py -- <spec.json>
#
# Hard rules (charter rule #12 — no silent fallback):
#   * Engine MUST be set to BLENDER_EEVEE_NEXT. Older builds expose
#     'BLENDER_EEVEE'. We try EEVEE-Next first; if Blender refuses, we exit
#     with a non-zero code and a precise reason — no fall through to
#     Workbench / Cycles.
#   * Refuse to start if $DISPLAY is set to anything OTHER than a
#     virtual-framebuffer display (xvfb-run sets :99 or higher; we accept
#     :NN where NN >= 99). Anything else means the host's real X server
#     leaked in (EGL contamination risk) and we abort.
#   * HDRI env path MUST exist; no procedural sky fallback.
#   * Character blend paths MUST exist; we link their default scene's
#     collection in. Empty list aborts.
#
# Output: H.264 mp4 at spec['outputMp4Path']. Duration = spec['durationSec'].

from __future__ import annotations

import json
import os
import re
import sys
from pathlib import Path

import bpy  # type: ignore[import-not-found]  — provided by Blender at runtime

from _blender51 import (  # noqa: E402  — sibling helper module
    apply_aces_pipeline as _apply_aces_pipeline,
    boot_banner as _boot_banner,
    link_lights_to_hero_collection as _link_lights_to_hero_collection,
    render_path_template as _render_path_template,
    set_vulkan_backend as _set_vulkan_backend,
    warm_eevee_cache as _warm_eevee_cache,
)


_NS = "tierc.eevee.render"
_DISPLAY_RE = re.compile(r"^:(\d+)(\.\d+)?$")


def _abort(axis: str, msg: str) -> "None":  # noqa: F821
    sys.stderr.write(f"[{_NS}.{axis}] {msg}\n")
    sys.stderr.flush()
    sys.exit(2)


def _read_spec() -> dict:
    if "--" not in sys.argv:
        _abort("spec", "expected `--` followed by spec path")
    sidecar = sys.argv[sys.argv.index("--") + 1]
    return json.loads(Path(sidecar).read_text(encoding="utf-8"))


def _check_display_guard() -> None:
    display = os.environ.get("DISPLAY", "")
    if not display:
        # Means xvfb-run did NOT wrap us — refuse rather than EGL-fallback.
        _abort("display",
               "DISPLAY is unset; this script requires `xvfb-run -a` to wrap it. "
               "Refusing to start to avoid EGL contamination.")
    m = _DISPLAY_RE.match(display)
    if not m:
        _abort("display", f"DISPLAY={display!r} is not a virtual framebuffer display.")
    n = int(m.group(1))
    if n < 99:
        # Real desktops typically use :0 / :1; xvfb-run picks :99 and up.
        _abort("display",
               f"DISPLAY=:{n} looks like a real X server (expected >= :99 from xvfb-run). "
               "Refusing to start.")


def _set_eevee_next_or_die() -> None:
    """Force EEVEE-Next; abort if the build does not expose it."""
    scene = bpy.context.scene
    target = "BLENDER_EEVEE_NEXT"
    try:
        scene.render.engine = target
    except (TypeError, ValueError) as ex:
        # Older Blender (pre-4.2) exposes only BLENDER_EEVEE. Tier-C lock plan
        # demands EEVEE-Next; refuse the older path.
        _abort("engine",
               f"Blender refused engine {target}: {ex}. "
               "Tier-C requires Blender 4.2+ with EEVEE-Next. No fallback.")
    if scene.render.engine != target:
        _abort("engine",
               f"Engine did not stick: requested {target}, got {scene.render.engine!r}.")


def _set_world_from_hdri(hdri_path: Path) -> None:
    if not hdri_path.is_file():
        _abort("hdri", f"hdriEnvPath does not exist: {hdri_path}")
    world = bpy.data.worlds.get("World") or bpy.data.worlds.new("World")
    world.use_nodes = True
    nt = world.node_tree
    for node in list(nt.nodes):
        nt.nodes.remove(node)
    bg = nt.nodes.new("ShaderNodeBackground")
    env = nt.nodes.new("ShaderNodeTexEnvironment")
    out = nt.nodes.new("ShaderNodeOutputWorld")
    env.image = bpy.data.images.load(str(hdri_path), check_existing=True)
    nt.links.new(env.outputs["Color"], bg.inputs["Color"])
    nt.links.new(bg.outputs["Background"], out.inputs["Surface"])
    bpy.context.scene.world = world


def _link_character_collections(blend_paths: list[Path]) -> None:
    if not blend_paths:
        _abort("characters", "characterBlendPaths is empty.")
    for p in blend_paths:
        if not p.is_file():
            _abort("characters", f"character blend missing: {p}")
        with bpy.data.libraries.load(str(p), link=False) as (data_from, data_to):
            # Link the first scene collection if available, else all objects.
            if data_from.collections:
                data_to.collections = [data_from.collections[0]]
            else:
                data_to.objects = list(data_from.objects)
        # Wire linked collections into the active scene.
        for coll in data_to.collections:
            if coll is not None:
                bpy.context.scene.collection.children.link(coll)
        for obj in getattr(data_to, "objects", []) or []:
            if obj is not None:
                bpy.context.scene.collection.objects.link(obj)


def _setup_camera(lens_mm: float, preset: str) -> None:
    cam_data = bpy.data.cameras.new("ShotCam")
    cam_data.lens = float(lens_mm)
    cam_obj = bpy.data.objects.new("ShotCam", cam_data)
    bpy.context.scene.collection.objects.link(cam_obj)
    # Deterministic camera placement per preset (no randomness).
    placements = {
        "establishing":   ((0.0, -8.0, 2.0),   (1.40,  0.0,  0.0)),
        "medium":         ((0.0, -4.5, 1.7),   (1.50,  0.0,  0.0)),
        "close-up":       ((0.0, -2.5, 1.6),   (1.55,  0.0,  0.0)),
        "over-shoulder":  ((1.5, -3.5, 1.7),   (1.50,  0.0,  0.4)),
        "low-angle":      ((0.0, -5.0, 0.5),   (1.20,  0.0,  0.0)),
        "default":        ((0.0, -6.0, 1.7),   (1.45,  0.0,  0.0)),
    }
    loc, rot = placements.get(preset, placements["default"])
    cam_obj.location = loc
    cam_obj.rotation_euler = rot
    bpy.context.scene.camera = cam_obj


def _setup_render_output(spec: dict) -> None:
    scene = bpy.context.scene
    scene.render.resolution_x = int(spec["widthPx"])
    scene.render.resolution_y = int(spec["heightPx"])
    scene.render.resolution_percentage = 100
    scene.render.fps = int(spec["fps"])
    duration = float(spec["durationSec"])
    n_frames = max(1, int(round(duration * scene.render.fps)))
    scene.frame_start = 1
    scene.frame_end = n_frames
    scene.render.image_settings.file_format = "FFMPEG"
    scene.render.ffmpeg.format = "MPEG4"
    scene.render.ffmpeg.codec = "H264"
    scene.render.ffmpeg.constant_rate_factor = "MEDIUM"
    scene.render.use_file_extension = False
    # Audit §8.8.1 — Path Template support. If the spec carries an
    # outputMp4Template field (with tokens like {job_id}, {scene_name},
    # {stage_id}, {seed}) we resolve it via b51.pathtpl; otherwise the
    # caller's raw outputMp4Path wins.
    tpl = spec.get("outputMp4Template")
    if tpl:
        resolved = _render_path_template(
            tpl,
            job_id=str(spec.get("jobId", "job")),
            scene_name=str(spec.get("sceneName", "scene")),
            stage_id=str(spec.get("stageId", "stage")),
            seed=int(spec.get("seed", 0)),
        )
        scene.render.filepath = resolved
        spec["_resolved_outputMp4Path"] = resolved
    else:
        scene.render.filepath = spec["outputMp4Path"]


def main() -> None:
    _check_display_guard()
    spec = _read_spec()

    bpy.ops.wm.read_factory_settings(use_empty=True)
    _boot_banner("render_eevee_xvfb")

    # Audit §8.1.1: switch to Vulkan backend BEFORE engine selection so
    # EEVEE-Next picks up the fast path on first frame.
    _set_vulkan_backend()

    _set_eevee_next_or_die()

    # Audit §8.1.1: warm EEVEE-Next shader cache once engine is set.
    _warm_eevee_cache()

    # Audit §8.2: AgX/ACES view transform.
    _apply_aces_pipeline()

    hdri = Path(spec["hdriEnvPath"])
    _set_world_from_hdri(hdri)

    char_paths = [Path(p) for p in spec.get("characterBlendPaths", [])]
    _link_character_collections(char_paths)

    # Audit §8.3.1: light-link to a hero collection if the spec
    # nominates one (e.g. 'Hero_Krishna'). Falls through silently when
    # not set so existing Tier-C C3 callers still work.
    _link_lights_to_hero_collection(spec.get("heroCollectionName"))

    _setup_camera(float(spec.get("lensMm", 50.0)),
                  str(spec.get("cameraPreset", "default")))
    _setup_render_output(spec)

    out_path = Path(spec.get("_resolved_outputMp4Path", spec["outputMp4Path"]))
    out_path.parent.mkdir(parents=True, exist_ok=True)

    # Animation render — encodes [frame_start, frame_end] as mp4 in one shot.
    bpy.ops.render.render(animation=True)

    if not out_path.is_file():
        _abort("output",
               f"render reported success but output mp4 missing at {out_path}")


if __name__ == "__main__":
    main()
