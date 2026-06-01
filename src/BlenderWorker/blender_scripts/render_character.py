# BL.3 — Blender entrypoint for character rendering.
#
# Master P0b uplift (2026-05-11): Blender 5.1 capability injection per
# audit Section 8.10. New 5.1 helpers (imported from _blender51):
#   make_skin_material()       — Principled BSDF multi-scatter SSS  (§8.4.2)
#   append_arp_human_rig()     — ARP HUMAN rig (replaces cylinder)   (§8.5.2)
#   apply_aces_pipeline()      — AgX/ACES view transform              (§8.2)
#
# Invoked by renderer.py as:
#     blender -b --factory-startup -P render_character.py -- <spec.json>
#
# Renders a single frame PNG of the requested character archetype.  The full
# BL.5 character library (.blend files keyed by archetype + Nativity) lands
# later — for now we synthesise a parametric proxy so the pipeline runs end
# to end and the audit trail captures real PNGs at the requested paths.

import json
import math
import os
import sys
from pathlib import Path

import bpy  # type: ignore[import-not-found]

from _blender51 import (  # noqa: E402  — sibling helper module
    append_arp_human_rig as _append_arp_human_rig,
    apply_aces_pipeline as _apply_aces_pipeline,
    boot_banner as _boot_banner,
    make_skin_material as _make_skin_material,
)


def _read_spec() -> dict:
    if "--" not in sys.argv:
        raise SystemExit("render_character.py: expected `--` followed by spec path")
    sidecar = sys.argv[sys.argv.index("--") + 1]
    return json.loads(Path(sidecar).read_text(encoding="utf-8"))


def _hex_to_rgba(hex_str: str, default=(0.7, 0.55, 0.45, 1.0)):
    s = (hex_str or "").lstrip("#").strip()
    if len(s) != 6:
        return default
    try:
        r = int(s[0:2], 16) / 255.0
        g = int(s[2:4], 16) / 255.0
        b = int(s[4:6], 16) / 255.0
        return (r, g, b, 1.0)
    except ValueError:
        return default


def _build_character(archetype: str, skin_tone: str, attire: str) -> None:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    _boot_banner("render_character")

    height = {
        "DivineWarrior": 2.10, "Sage": 1.85, "Devotee": 1.70, "CommonPerson": 1.72,
    }.get(archetype, 1.75)

    # Pick the trailing #hex if the caller embedded one, else descriptor → tone.
    skin_rgba = _hex_to_rgba(skin_tone.split("#")[-1] if "#" in skin_tone else "")
    attire_palette = {
        "saffron-robes":   (0.92, 0.42, 0.10, 1.0),
        "white-dhoti":     (0.95, 0.93, 0.88, 1.0),
        "warrior-armor":   (0.45, 0.42, 0.40, 1.0),
        "royal-silk":      (0.55, 0.10, 0.32, 1.0),
        "rural-cotton":    (0.62, 0.55, 0.42, 1.0),
    }
    attire_rgba = attire_palette.get(attire, (0.55, 0.45, 0.35, 1.0))

    # Audit §8.4.2: Principled BSDF skin with multi-scatter SSS.
    skin_mat = _make_skin_material(
        name=f"skin_{archetype}",
        base_color=skin_rgba,
    )
    attire_mat = bpy.data.materials.new(name=f"attire_{archetype}")
    attire_mat.use_nodes = True
    # Attire material gets a baseline diffuse channel (no SSS) — cloth, not skin.
    if attire_mat.node_tree is not None:
        bsdf = attire_mat.node_tree.nodes.get("Principled BSDF")
        if bsdf is not None and "Base Color" in bsdf.inputs:
            try:
                bsdf.inputs["Base Color"].default_value = attire_rgba
            except (TypeError, ValueError):
                pass

    # Audit §8.5.2: try ARP HUMAN rig for the body. Honest fallback to
    # the legacy iso-sphere head + cylinder body if ARP is unavailable
    # on this build (e.g. install_arp.py was not run yet).
    rig = _append_arp_human_rig()
    if rig is None:
        bpy.ops.mesh.primitive_uv_sphere_add(
            radius=0.16, location=(0, 0, height - 0.16),
        )
        head = bpy.context.object
        bpy.ops.mesh.primitive_cylinder_add(
            radius=0.30, depth=height - 0.4,
            location=(0, 0, (height - 0.4) / 2),
        )
        body = bpy.context.object
        if skin_mat is not None:
            head.data.materials.append(skin_mat)
        body.data.materials.append(attire_mat)
    else:
        # ARP rig present — apply skin/attire materials to its mesh
        # children when discoverable. The rig hierarchy varies between
        # rig templates, so we attach to any mesh objects in selection.
        if skin_mat is not None or attire_mat is not None:
            for obj in bpy.context.selected_objects:
                if obj.type != "MESH":
                    continue
                name = obj.name.lower()
                if skin_mat is not None and any(
                    k in name for k in ("head", "face", "skin")
                ):
                    obj.data.materials.append(skin_mat)
                elif attire_mat is not None:
                    obj.data.materials.append(attire_mat)


def _light_and_camera(lighting: str) -> None:
    intensity = {
        "warm-golden":     (1.10, (1.00, 0.85, 0.55, 1.0)),
        "cool-blue":       (0.90, (0.55, 0.75, 1.00, 1.0)),
        "studio-neutral":  (1.00, (1.00, 1.00, 1.00, 1.0)),
    }.get(lighting, (1.00, (1.00, 1.00, 1.00, 1.0)))
    mult, colour = intensity

    bpy.ops.object.light_add(type="AREA", location=(2.0, -2.5, 3.0))
    key = bpy.context.object
    key.data.energy = 800 * mult
    key.data.color  = colour[:3]

    bpy.ops.object.light_add(type="AREA", location=(-2.0, -1.0, 2.5))
    fill = bpy.context.object
    fill.data.energy = 250 * mult

    bpy.ops.object.camera_add(location=(0.0, -2.4, 1.6),
                              rotation=(math.radians(88), 0, 0))
    cam = bpy.context.object
    cam.data.lens = 60.0
    bpy.context.scene.camera = cam


def _configure_png_render(out_path: str) -> None:
    scene = bpy.context.scene
    scene.render.resolution_x = 1024
    scene.render.resolution_y = 1024
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_depth = "8"
    scene.render.image_settings.color_mode = "RGBA"
    if "BLENDER_EEVEE_NEXT" in {e.identifier for e in
            bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items}:
        scene.render.engine = "BLENDER_EEVEE_NEXT"
    else:
        scene.render.engine = "BLENDER_EEVEE"
    scene.render.filepath = out_path
    scene.render.use_file_extension = False


def main() -> int:
    spec = _read_spec()
    out_path = spec.get("__resolved_output__") or spec["OutputPngPath"]
    archetype  = spec.get("Archetype", "Sage")
    skin_tone  = spec.get("SkinTone", "warm-brown")
    attire     = spec.get("Attire", "rural-cotton")
    lighting   = spec.get("Lighting", "warm-golden")

    print(f"[render_character] BEGIN job={spec.get('JobId')} arch={archetype} "
          f"attire={attire} lighting={lighting} out={out_path}")

    _build_character(archetype, skin_tone, attire)
    _light_and_camera(lighting)
    _apply_aces_pipeline()
    _configure_png_render(out_path)
    bpy.ops.render.render(write_still=True)

    if not os.path.isfile(out_path):
        print(f"[render_character] ERROR: output file not found at {out_path}", file=sys.stderr)
        return 2
    print(f"[render_character] DONE {out_path} ({os.path.getsize(out_path)} bytes)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
