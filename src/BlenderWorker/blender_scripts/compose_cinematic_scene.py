# KAN-34 — Cinematic3D scene composer.
#
# Master P0b uplift (2026-05-11): Blender 5.1 capability injection per
# audit Section 8.10. New 5.1 helpers (imported from _blender51):
#   apply_4_5_light_stops()                 (audit §8.3.2)
#   apply_aces_pipeline()                   (audit §8.2)
#   load_cinematic_spec_bundle_gn()         (audit §8.5.1)
#   apply_sequencer_compositor_modifier()   (audit §8.7.1)
#
# Invoked headlessly by BlenderWorker's HTTP sidecar:
#   blender -b --factory-startup -P compose_cinematic_scene.py -- spec.json
#
# Spec JSON shape:
# {
#   "envBlendPath":          "/app/media/firstmovie/environments/<id>/template.blend",
#   "characterBlendPaths":   ["/app/media/firstmovie/rigging/krishna.rigged.blend", ...],
#   "outputMp4Path":         "/app/media/firstmovie/cinematic3d/b01.silent.mp4",
#   "durationSec":            10.0,
#   "fps":                    24,
#   "widthPx":                1920,
#   "heightPx":               1080,
#   "lighting":              "rim-golden",     # see _LIGHTING_PRESETS
#   "lensMm":                  50.0,
#   "cameraPreset":           "medium-track"   # see _CAMERA_PRESETS
# }
#
# Strategy:
#   1. Append all collections from each input .blend into the active scene.
#   2. Place every appended character collection at staggered hero spots.
#   3. Build a key+fill+rim 3-point rig coloured by the lighting preset.
#   4. Add a camera, point it at the centre of the character cluster, and
#      assign focal length from spec.lensMm.
#   5. Render with EEVEE Next (fast, GPU-friendly), 24fps H.264 MP4.
#
# Errors abort the process with a non-zero exit code so the worker can
# surface the failure honestly instead of producing a silent empty file.

import json
import math
import os
import sys
from pathlib import Path

import bpy  # type: ignore[import-not-found]

from _blender51 import (  # noqa: E402  — sibling helper module
    apply_4_5_light_stops as _apply_4_5_light_stops,
    apply_aces_pipeline as _apply_aces_pipeline,
    apply_sequencer_compositor_modifier as _apply_sequencer_compositor_modifier,
    boot_banner as _boot_banner,
    load_cinematic_spec_bundle_gn as _load_cinematic_spec_bundle_gn,
)


def _read_spec() -> dict:
    if "--" not in sys.argv:
        raise SystemExit("compose_cinematic_scene.py: expected `--` followed by spec path")
    sidecar = sys.argv[sys.argv.index("--") + 1]
    return json.loads(Path(sidecar).read_text(encoding="utf-8"))


# ── Lighting presets ────────────────────────────────────────────────────────
# Tuples are (key_energy, fill_energy, rim_energy, key_rgb, fill_rgb, rim_rgb).
_LIGHTING_PRESETS = {
    "rim-golden":         (1100, 320, 700, (1.0, 0.92, 0.72), (0.95, 0.95, 1.0), (1.0, 0.78, 0.30)),
    "high-contrast-warm": (1300, 180, 600, (1.0, 0.85, 0.65), (1.0, 0.85, 0.85), (1.0, 0.55, 0.20)),
    "soft-natural":       ( 800, 500, 350, (1.0, 0.97, 0.94), (0.95, 0.97, 1.0), (1.0, 0.95, 0.90)),
    "low-key-cool":       ( 700, 200, 450, (0.78, 0.88, 1.0), (0.55, 0.65, 0.90), (0.85, 0.95, 1.0)),
    "low-key-warm":       ( 700, 200, 450, (1.0, 0.78, 0.55), (0.85, 0.65, 0.45), (1.0, 0.65, 0.30)),
    "epic-overhead":      (1500, 400, 900, (1.0, 0.95, 0.85), (1.0, 0.92, 0.92), (1.0, 0.80, 0.55)),
    "default":            (1000, 400, 600, (1.0, 1.0, 1.0),    (1.0, 1.0, 1.0),    (1.0, 1.0, 1.0)),
}


# ── Camera presets ─────────────────────────────────────────────────────────
# Each preset returns (location, rotation_euler, focal_mm_default).
_CAMERA_PRESETS = {
    "establishing":   ((0.0, -8.5, 2.5), (math.radians(82), 0.0, 0.0),                24.0),
    "medium":         ((1.5, -4.5, 1.7), (math.radians(85), 0.0, math.radians(15)),   50.0),
    "close-up":       ((0.6, -2.3, 1.65),(math.radians(88), 0.0, math.radians(8)),    85.0),
    "low-angle":      ((1.0, -3.5, 0.8), (math.radians(70), 0.0, math.radians(12)),   35.0),
    "over-shoulder":  ((-1.6, -2.8, 1.8),(math.radians(86), 0.0, math.radians(-22)),  50.0),
    "default":        ((0.0, -6.0, 1.7), (math.radians(85), 0.0, 0.0),                50.0),
}


def _reset_scene() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)


def _append_blend_collections(blend_path: str, dst_locations: list[tuple[float, float, float]]) -> list[str]:
    """
    Append every top-level collection from blend_path into the active scene.
    Returns the list of created collection names. The first collection is
    moved to dst_locations[0], second to dst_locations[1], etc.
    """
    blend_path = str(blend_path)
    if not Path(blend_path).is_file():
        raise SystemExit(f"compose: input .blend not found on disk: {blend_path}")

    before = {c.name for c in bpy.data.collections}
    with bpy.data.libraries.load(blend_path, link=False) as (data_from, data_to):
        # Append every collection, fall back to objects if there are no collections.
        data_to.collections = list(data_from.collections)
        if not data_from.collections:
            data_to.objects = list(data_from.objects)

    # Link new collections into the scene.
    new_collections: list[str] = []
    for coll in bpy.data.collections:
        if coll.name in before:
            continue
        if coll.name not in bpy.context.scene.collection.children:
            bpy.context.scene.collection.children.link(coll)
        new_collections.append(coll.name)

    # If nothing got linked via collections (asset was object-only), park orphans
    # into the scene root collection so they render.
    if not new_collections:
        root = bpy.context.scene.collection
        for obj in bpy.data.objects:
            if obj.users == 0 and obj.name not in root.objects:
                root.objects.link(obj)

    # Place each appended collection at the corresponding hero spot.
    for idx, coll_name in enumerate(new_collections):
        if idx >= len(dst_locations):
            break
        target = dst_locations[idx]
        coll = bpy.data.collections.get(coll_name)
        if not coll:
            continue
        # Translate the root-most parents only — keep local rig hierarchy intact.
        for obj in coll.objects:
            if obj.parent is None:
                obj.location.x += target[0]
                obj.location.y += target[1]
                obj.location.z += target[2]

    return new_collections


def _hero_spots_for(n_chars: int) -> list[tuple[float, float, float]]:
    """Hand-tuned ground positions facing -Y (camera direction)."""
    if n_chars <= 1:
        return [(0.0, 0.0, 0.0)]
    if n_chars == 2:
        return [(-1.0, 0.0, 0.0), (1.0, 0.0, 0.0)]
    if n_chars == 3:
        return [(-1.6, 0.4, 0.0), (0.0, 0.0, 0.0), (1.6, 0.4, 0.0)]
    return [((idx - (n_chars - 1) / 2.0) * 1.4, (idx % 2) * 0.4, 0.0) for idx in range(n_chars)]


def _add_three_point_lighting(preset_name: str) -> None:
    p = _LIGHTING_PRESETS.get(preset_name, _LIGHTING_PRESETS["default"])
    key_e, fill_e, rim_e, key_rgb, fill_rgb, rim_rgb = p

    def _add(name: str, kind: str, loc, energy, rgb, rot=(0.0, 0.0, 0.0)):
        bpy.ops.object.light_add(type=kind, location=loc, rotation=rot)
        ob = bpy.context.object
        ob.name = name
        ob.data.energy = energy
        ob.data.color = rgb
        if kind == "AREA":
            ob.data.size = 3.0

    _add("KEY",  "AREA", ( 4.0, -3.0, 4.5), key_e,  key_rgb,  (math.radians( 55), 0.0, math.radians( 45)))
    _add("FILL", "AREA", (-3.5, -1.5, 3.0), fill_e, fill_rgb, (math.radians( 60), 0.0, math.radians(-30)))
    _add("RIM",  "AREA", ( 0.0,  4.0, 4.0), rim_e,  rim_rgb,  (math.radians(-50), 0.0, math.radians(180)))


def _set_camera(preset_name: str, lens_mm: float) -> None:
    loc, rot, default_lens = _CAMERA_PRESETS.get(preset_name, _CAMERA_PRESETS["default"])
    cam_data = bpy.data.cameras.new(name="ShotCamera")
    cam_data.lens = float(lens_mm) if lens_mm and lens_mm > 0 else default_lens
    cam_obj = bpy.data.objects.new("ShotCamera", cam_data)
    bpy.context.scene.collection.objects.link(cam_obj)
    cam_obj.location = loc
    cam_obj.rotation_euler = rot
    bpy.context.scene.camera = cam_obj


def _configure_render(output_mp4: str, duration_sec: float, fps: int, width: int, height: int) -> None:
    scene = bpy.context.scene
    scene.render.resolution_x = int(width)
    scene.render.resolution_y = int(height)
    # RENDER_RESOLUTION_PERCENTAGE lets us downscale (e.g. 50 -> 720p from 1440p)
    # for fast smoke renders without changing dispatcher contracts. The
    # legacy env-var CYCLES_RESOLUTION_PERCENTAGE is honoured for backward
    # compatibility.
    pct = os.environ.get("RENDER_RESOLUTION_PERCENTAGE") \
        or os.environ.get("CYCLES_RESOLUTION_PERCENTAGE", "100")
    scene.render.resolution_percentage = int(pct)
    scene.render.fps = int(fps)

    n_frames = max(1, int(round(float(duration_sec) * float(fps))))
    scene.frame_start = 1
    scene.frame_end   = n_frames

    # Master P0b (audit Section 8.10): Tier-C C3 contract is EEVEE-Next.
    # When this script is invoked under xvfb-run (DISPLAY=:99) EEVEE-Next
    # has the EGL surface it needs. When invoked outside xvfb (legacy
    # BL.4 path via render_scene.py shim), DISPLAY is unset and EEVEE
    # cannot acquire a GL context — we honestly fall back to Cycles GPU.
    #
    # Override either direction with env-var BHARAT_RENDER_ENGINE
    # ("EEVEE_NEXT" or "CYCLES").
    explicit = os.environ.get("BHARAT_RENDER_ENGINE", "").upper().strip()
    has_display = bool(os.environ.get("DISPLAY"))
    engines = {e.identifier for e in
               bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items}

    use_eevee = False
    if explicit == "EEVEE_NEXT":
        use_eevee = True
    elif explicit in ("CYCLES", "CYCLES_GPU"):
        use_eevee = False
    else:
        use_eevee = has_display  # auto: EEVEE under xvfb, Cycles otherwise

    if use_eevee:
        eevee_id = (
            "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in engines
            else "BLENDER_EEVEE"
        )
        scene.render.engine = eevee_id
        print(
            f"[compose] engine={eevee_id} (DISPLAY={os.environ.get('DISPLAY')!r})",
            flush=True,
        )
    else:
        scene.render.engine = "CYCLES"
        cycles = scene.cycles
        cycles.samples = int(os.environ.get("CYCLES_SAMPLES", "16"))
        cycles.use_denoising = True
        cycles.device = "CPU"  # promoted below if a GPU is found
        try:
            prefs = bpy.context.preferences.addons["cycles"].preferences
            for backend in ("CUDA", "OPTIX"):
                try:
                    prefs.compute_device_type = backend
                except TypeError:
                    continue
                try:
                    prefs.refresh_devices()
                except Exception:
                    pass
                gpu_devices = [d for d in prefs.devices if d.type == backend]
                print(
                    f"[compose] Cycles backend={backend} found "
                    f"{len(gpu_devices)} device(s): "
                    + ", ".join(f"{d.name}({d.type})" for d in gpu_devices),
                    flush=True,
                )
                if gpu_devices:
                    for d in prefs.devices:
                        d.use = (d.type == backend)
                    cycles.device = "GPU"
                    print(
                        f"[compose] Cycles using GPU backend={backend}",
                        flush=True,
                    )
                    break
            if cycles.device != "GPU":
                print(
                    "[compose] No CUDA/OPTIX device available — using CPU",
                    flush=True,
                )
        except Exception as ex:
            cycles.device = "CPU"
            print(
                f"[compose] Cycles GPU init failed, using CPU: {ex}",
                flush=True,
            )

    scene.render.image_settings.file_format = "FFMPEG"
    scene.render.ffmpeg.format = "MPEG4"
    scene.render.ffmpeg.codec = "H264"
    scene.render.ffmpeg.constant_rate_factor = "MEDIUM"
    scene.render.ffmpeg.audio_codec = "NONE"

    out_dir = Path(output_mp4).parent
    out_dir.mkdir(parents=True, exist_ok=True)
    # Setting use_file_extension=False + a filepath that already ends in .mp4
    # tells Blender to write to that exact path (no '0001-NNNN' suffix).
    scene.render.use_file_extension = False
    scene.render.filepath = str(Path(output_mp4))


def main() -> None:
    spec = _read_spec()

    env_blend           = spec["envBlendPath"]
    character_blends    = list(spec.get("characterBlendPaths") or [])
    output_mp4          = spec["outputMp4Path"]
    duration_sec        = float(spec.get("durationSec", 6.0))
    fps                 = int(spec.get("fps", 24))
    width               = int(spec.get("widthPx", 1920))
    height              = int(spec.get("heightPx", 1080))
    lighting            = str(spec.get("lighting") or "default")
    lens_mm             = float(spec.get("lensMm", 50.0))
    camera_preset       = str(spec.get("cameraPreset") or "default")

    print(f"[compose] env={env_blend} chars={len(character_blends)} out={output_mp4} "
          f"dur={duration_sec}s fps={fps} {width}x{height} lighting={lighting} "
          f"cam={camera_preset} lens={lens_mm}mm")

    _reset_scene()
    _boot_banner("compose_cinematic_scene")

    # Audit §8.2: view-transform first so subsequent material previews
    # reflect the final film-grade colour.
    _apply_aces_pipeline()

    # Audit §8.5.1: load the typed CinematicSpec Bundle GN if the spec
    # nominates a loader blend. Honest pass-through when absent.
    spec_bundle_blend = spec.get("cinematicSpecBundleBlendPath")
    if spec_bundle_blend:
        _load_cinematic_spec_bundle_gn(spec_bundle_blend)

    # 1. Environment first (occupies world-space at origin).
    _append_blend_collections(env_blend, [(0.0, 0.0, 0.0)])

    # 2. Characters at staggered hero spots.
    hero_spots = _hero_spots_for(len(character_blends))
    for idx, blend_path in enumerate(character_blends):
        spot = hero_spots[idx] if idx < len(hero_spots) else (0.0, 0.0, 0.0)
        _append_blend_collections(blend_path, [spot])

    # 3. Lighting.
    _add_three_point_lighting(lighting)

    # Audit §8.3.2: layer 5.1 direct light-stop controls on top of the
    # baseline 3-point rig. Spec fields: exposureEv, lightTemperatureK,
    # normalizeLights.
    _apply_4_5_light_stops(
        exposure_ev=float(spec.get("exposureEv", 0.0)),
        temperature_k=spec.get("lightTemperatureK"),
        normalize=bool(spec.get("normalizeLights", False)),
    )

    # 4. Camera.
    _set_camera(camera_preset, lens_mm)

    # Audit §8.7.1: per-strip Sequencer Compositor Modifier (no-op
    # when the scene has no sequence editor strips; logged truthfully).
    _apply_sequencer_compositor_modifier()

    # 5. Render config + go.
    _configure_render(output_mp4, duration_sec, fps, width, height)

    print(f"[compose] starting EEVEE render to {output_mp4}")
    bpy.ops.render.render(animation=True)

    # Blender's animation render writes <basepath><frame>.mp4 OR <basepath>.mp4
    # depending on extension. Normalise to the requested path.
    produced_candidates = [
        Path(output_mp4),
        Path(output_mp4).with_suffix(".mp4"),
        Path(str(Path(output_mp4).with_suffix("")) + "0001-{:04d}.mp4".format(int(round(duration_sec * fps)))),
    ]
    final = None
    for cand in produced_candidates:
        if cand.is_file() and cand.stat().st_size > 0:
            final = cand
            break
    if final is None:
        # Last-chance: scan directory for the fresh mp4 with the basename.
        base = Path(output_mp4).stem
        parent = Path(output_mp4).parent
        for cand in parent.glob(f"{base}*.mp4"):
            if cand.is_file() and cand.stat().st_size > 0:
                final = cand
                break
    if final is None:
        raise SystemExit(f"[compose] Blender render produced no mp4 near {output_mp4}")

    if str(final) != str(Path(output_mp4)):
        target = Path(output_mp4)
        if target.exists():
            target.unlink()
        final.rename(target)

    print(f"[compose] render OK -> {output_mp4} ({Path(output_mp4).stat().st_size} bytes)")


if __name__ == "__main__":
    main()
