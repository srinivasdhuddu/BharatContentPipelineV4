# BL.4 / Master P0b shim - Blender entrypoint for scene rendering.
#
# Master P0b uplift (2026-05-11) per audit Section 8.10: this file is
# now a thin compatibility shim that synthesises a CinematicSpec and
# delegates to compose_cinematic_scene.py. The legacy palette-world +
# archetype-proxy implementation is preserved at runtime ONLY as a
# fallback when the env blend path is missing (i.e. tests that call
# render_scene.py with a synthesised spec that does not point at a
# real env .blend on disk).
#
# Invoked by renderer.py as:
#     blender -b --factory-startup -P render_scene.py -- <spec.json>
#
# Spec JSON shape (legacy renderer.py contract):
# {
#   "Archetype":           "Sage",
#   "Environment":         "ForestGlade",
#   "CameraPreset":        "MediumPortrait",
#   "OutputMp4Path":       "/app/media/.../scene_NN.mp4",
#   "ProceduralIntensity": 0.7,
#   "JobId":               "...",
#   "SceneNumber":         1
# }

import json
import math
import os
import sys
import tempfile
from pathlib import Path

import bpy  # type: ignore[import-not-found]

from _blender51 import (  # noqa: E402 - sibling helper module
    apply_4_5_light_stops as _apply_4_5_light_stops,
    apply_aces_pipeline as _apply_aces_pipeline,
    boot_banner as _boot_banner,
)


_NS = "tierc.scene.shim"


def _read_spec() -> dict:
    if "--" not in sys.argv:
        raise SystemExit("render_scene.py: expected `--` followed by spec path")
    sidecar = sys.argv[sys.argv.index("--") + 1]
    return json.loads(Path(sidecar).read_text(encoding="utf-8"))


# Mapping from legacy preset names to 5.1 composer preset names.
_CAMERA_PRESET_MAP = {
    "WideHero":            "establishing",
    "MediumPortrait":      "medium",
    "LowAngleEpic":        "low-angle",
    "HighAngleSpiritual":  "establishing",
    "OverShoulder":        "over-shoulder",
}


def _resolve_env_blend(env: str) -> str | None:
    """Resolve env name to a .blend path via ENV_BLEND_<NAME> env-var."""
    var = f"ENV_BLEND_{env.upper()}"
    val = os.environ.get(var)
    if val and Path(val).is_file():
        print(f"[{_NS}] env={env} -> {val}", flush=True)
        return val
    print(f"[{_NS}] env={env} has no resolved blend ({var} unset)", flush=True)
    return None


def _delegate_to_composer(spec: dict, env_blend: str) -> int:
    """Build a CinematicSpec and invoke compose_cinematic_scene.main()."""
    archetype = spec.get("Archetype", "Sage")
    environment = spec.get("Environment", "ForestGlade")
    cam_legacy = spec.get("CameraPreset", "MediumPortrait")
    out_path = spec.get("__resolved_output__") or spec["OutputMp4Path"]

    lighting = {
        "TempleInterior":  "low-key-warm",
        "Riverbank":       "soft-natural",
        "ForestGlade":     "soft-natural",
        "MountainPeak":    "high-contrast-warm",
        "VillageSquare":   "soft-natural",
        "PalaceCourt":     "rim-golden",
        "DesertExpanse":   "high-contrast-warm",
        "BattlefieldDawn": "rim-golden",
    }.get(environment, "default")

    composer_spec = {
        "envBlendPath":        env_blend,
        "characterBlendPaths": [],
        "outputMp4Path":       out_path,
        "durationSec":         float(spec.get("DurationSec", 8.0)),
        "fps":                 int(spec.get("Fps", 24)),
        "widthPx":             int(spec.get("WidthPx", 1920)),
        "heightPx":            int(spec.get("HeightPx", 1080)),
        "lighting":            lighting,
        "lensMm":              float(spec.get("LensMm", 50.0)),
        "cameraPreset":        _CAMERA_PRESET_MAP.get(cam_legacy, "default"),
        "exposureEv":          float(spec.get("ExposureEv", 0.0)),
        "normalizeLights":     bool(spec.get("NormalizeLights", False)),
    }

    tmp = tempfile.NamedTemporaryFile(
        prefix="render_scene_shim_", suffix=".json", delete=False, mode="w",
        encoding="utf-8",
    )
    json.dump(composer_spec, tmp)
    tmp.flush()
    tmp.close()

    saved_argv = sys.argv
    sys.argv = ["compose_cinematic_scene.py", "--", tmp.name]
    try:
        import compose_cinematic_scene  # noqa: WPS433 - sibling
        compose_cinematic_scene.main()
        if not os.path.isfile(out_path):
            print(f"[{_NS}] composer did not produce {out_path}", file=sys.stderr)
            return 2
        print(
            f"[{_NS}] DONE via composer {out_path} "
            f"({os.path.getsize(out_path)} bytes)",
        )
        return 0
    finally:
        sys.argv = saved_argv
        try:
            os.unlink(tmp.name)
        except OSError:
            pass


# ---------------------------------------------------------------------------
# Legacy fallback path (palette world + archetype proxy + 3-point lights).
# ---------------------------------------------------------------------------

def _reset_scene() -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)


def _set_world(env: str) -> None:
    palette = {
        "TempleInterior":   (0.08, 0.05, 0.02, 1.0),
        "Riverbank":        (0.18, 0.34, 0.42, 1.0),
        "ForestGlade":      (0.05, 0.22, 0.10, 1.0),
        "MountainPeak":     (0.55, 0.62, 0.78, 1.0),
        "VillageSquare":    (0.42, 0.34, 0.18, 1.0),
        "PalaceCourt":      (0.55, 0.42, 0.18, 1.0),
        "DesertExpanse":    (0.78, 0.55, 0.32, 1.0),
        "BattlefieldDawn":  (0.62, 0.32, 0.22, 1.0),
    }
    rgba = palette.get(env, (0.10, 0.10, 0.12, 1.0))
    world = bpy.data.worlds.new("World") if not bpy.data.worlds else bpy.data.worlds[0]
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = rgba
        bg.inputs[1].default_value = 1.6
    bpy.context.scene.world = world


def _add_ground(env: str) -> None:
    bpy.ops.mesh.primitive_plane_add(size=40, location=(0, 0, 0))
    plane = bpy.context.object
    mat = bpy.data.materials.new(name=f"ground_{env}")
    mat.diffuse_color = (0.18, 0.16, 0.12, 1.0)
    plane.data.materials.append(mat)


def _add_archetype_proxy(archetype: str) -> None:
    height = {
        "DivineWarrior":  2.10,
        "Sage":           1.85,
        "Devotee":        1.70,
        "CommonPerson":   1.72,
    }.get(archetype, 1.75)
    bpy.ops.mesh.primitive_uv_sphere_add(
        radius=0.30, location=(0, 0, height - 0.30),
    )
    head = bpy.context.object
    head.name = f"head_{archetype}"
    bpy.ops.mesh.primitive_cylinder_add(
        radius=0.35, depth=height - 0.6,
        location=(0, 0, (height - 0.6) / 2),
    )
    body = bpy.context.object
    body.name = f"body_{archetype}"
    palette = {
        "DivineWarrior":  (0.85, 0.65, 0.20, 1.0),
        "Sage":           (0.92, 0.82, 0.55, 1.0),
        "Devotee":        (0.90, 0.40, 0.15, 1.0),
        "CommonPerson":   (0.55, 0.45, 0.35, 1.0),
    }
    mat = bpy.data.materials.new(name=f"mat_{archetype}")
    mat.diffuse_color = palette.get(archetype, (0.7, 0.7, 0.7, 1.0))
    body.data.materials.append(mat)
    head.data.materials.append(mat)


def _add_three_point_lighting(intensity: float = 1.0) -> None:
    def light(name, kind, loc, energy, rot=(0, 0, 0)):
        bpy.ops.object.light_add(type=kind, location=loc, rotation=rot)
        ob = bpy.context.object
        ob.name = name
        ob.data.energy = energy * intensity

    light("key_light",  "AREA", ( 4.0,  -3.0, 4.5), 850, ( math.radians(55), 0, math.radians(45)))
    light("fill_light", "AREA", (-3.5,  -1.5, 3.0), 350, ( math.radians(60), 0, math.radians(-30)))
    light("rim_light",  "AREA", ( 0.0,   4.0, 4.0), 500, ( math.radians(-50), 0, math.radians(180)))


def _set_camera(preset: str) -> None:
    presets = {
        "WideHero":           ((0.0,  -8.0, 1.7),  (math.radians(85),  0, 0),                       35.0),
        "MediumPortrait":     ((0.0,  -4.0, 1.6),  (math.radians(88),  0, 0),                       50.0),
        "LowAngleEpic":       ((0.0,  -5.0, 0.6),  (math.radians(75),  0, 0),                       28.0),
        "HighAngleSpiritual": ((0.0,  -3.0, 4.0),  (math.radians(110), 0, 0),                       35.0),
        "OverShoulder":       ((1.5,  -3.0, 1.6),  (math.radians(88),  0, math.radians(20)),        50.0),
    }
    loc, rot, focal = presets.get(preset, presets["MediumPortrait"])
    bpy.ops.object.camera_add(location=loc, rotation=rot)
    cam = bpy.context.object
    cam.data.lens = focal
    bpy.context.scene.camera = cam


def _configure_render(out_path: str, fps: int = 24, seconds: int = 8) -> None:
    scene = bpy.context.scene
    scene.render.resolution_x = 1920
    scene.render.resolution_y = 1080
    scene.render.resolution_percentage = 100
    scene.render.fps = fps
    scene.frame_start = 1
    scene.frame_end   = max(fps, fps * seconds)
    engines = {e.identifier for e in
               bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items}
    if "BLENDER_EEVEE_NEXT" in engines:
        scene.render.engine = "BLENDER_EEVEE_NEXT"
    else:
        scene.render.engine = "BLENDER_EEVEE"
    scene.render.image_settings.file_format = "FFMPEG"
    scene.render.ffmpeg.format = "MPEG4"
    scene.render.ffmpeg.codec  = "H264"
    scene.render.ffmpeg.constant_rate_factor = "MEDIUM"
    scene.render.ffmpeg.gopsize = fps * 2
    scene.render.filepath = out_path


def _legacy_render(spec: dict) -> int:
    out_path = spec.get("__resolved_output__") or spec["OutputMp4Path"]
    archetype = spec.get("Archetype", "Sage")
    environment = spec.get("Environment", "ForestGlade")
    camera_preset = spec.get("CameraPreset", "MediumPortrait")
    intensity = float(spec.get("ProceduralIntensity", 0.7) or 0.7)

    print(
        f"[{_NS}] legacy-fallback job={spec.get('JobId')} "
        f"arch={archetype} env={environment} cam={camera_preset} out={out_path}",
    )

    _reset_scene()
    _boot_banner("render_scene (legacy)")
    _apply_aces_pipeline()
    _set_world(environment)
    _add_ground(environment)
    _add_archetype_proxy(archetype)
    _add_three_point_lighting(intensity=0.6 + 0.6 * intensity)
    _apply_4_5_light_stops(
        exposure_ev=float(spec.get("ExposureEv", 0.0)),
        normalize=bool(spec.get("NormalizeLights", False)),
    )
    _set_camera(camera_preset)
    _configure_render(out_path)
    bpy.ops.render.render(animation=True)

    if not os.path.isfile(out_path):
        print(f"[{_NS}] ERROR: output file not found at {out_path}", file=sys.stderr)
        return 2
    print(f"[{_NS}] DONE legacy {out_path} ({os.path.getsize(out_path)} bytes)")
    return 0


def main() -> int:
    spec = _read_spec()
    environment = spec.get("Environment", "ForestGlade")
    env_blend = _resolve_env_blend(environment)
    if env_blend is not None:
        return _delegate_to_composer(spec, env_blend)
    return _legacy_render(spec)


if __name__ == "__main__":
    sys.exit(main())
