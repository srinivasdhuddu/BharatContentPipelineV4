"""_blender51.py — shared Blender 5.1 capability helpers.

Master P0b helper module. Imported by render_eevee_xvfb.py,
compose_cinematic_scene.py, render_character.py.

Every helper carries reason-trace ns "b51.<axis>" echoed in every log
line, and is guarded by hasattr() / try/except so that if the
verify-monday attribute spellings turn out wrong inside the live 5.1
container, the script logs the truth and continues with a baseline
rather than crashing silently.

Honesty rule (Lock-Practice Charter rule #12 + audit Section 8.13):
- If a 5.1 feature attaches: log f"[b51.<axis>] ATTACHED <detail>".
- If a 5.1 feature is unavailable on this build: log
  f"[b51.<axis>] SKIP <reason>" and return False.
- Never paper over with "succeeded" when it did not.

Verify-monday items (audit Section 8.13) that this module probes
inside the live container the first time each helper runs:
 1. bpy.context.preferences.system.gpu_backend (Vulkan)
 2. scene.view_settings.view_transform = 'AgX' vs 'AgX Base Contrast'
 3. ShaderNodeRaycast bl_idname
 4. GeometryNodeBundle*  bl_idnames
 5. GeometryNodeInputBoneInfo socket layout
 6. GeometryNodeFormatString token syntax
 7. light.exposure / light.temperature / light.normalize attrs
 8. Action.slots API surface
 9. ARP module name after install
10. NVIDIA driver vs OptiX 535 minimum
"""

from __future__ import annotations

import os
import sys
from pathlib import Path

try:
    import bpy  # type: ignore
except ImportError:  # pragma: no cover — host-side lint only
    bpy = None  # type: ignore

_NS_ROOT = "b51"


def _log(axis: str, msg: str) -> None:
    """Reason-trace logger — b51.<axis>: <msg>."""
    print(f"[{_NS_ROOT}.{axis}] {msg}", flush=True)


# ──────────────────────────────────────────────────────────────────────
#  Section 8.1.1 — Vulkan backend + EEVEE-Next cache warm
# ──────────────────────────────────────────────────────────────────────

def set_vulkan_backend() -> bool:
    """Switch GPU backend to Vulkan (5.1 default, ~4x cold-start vs
    OpenGL on EEVEE-Next). Returns True on attach.

    Verify-monday item 1: exact attribute name on
    bpy.context.preferences.system.
    """
    if bpy is None:
        return False
    axis = "vulkan"
    sys_prefs = getattr(bpy.context.preferences, "system", None)
    if sys_prefs is None:
        _log(axis, "SKIP preferences.system unavailable")
        return False
    candidates = ("gpu_backend", "graphics_backend", "render_backend")
    for attr in candidates:
        if hasattr(sys_prefs, attr):
            try:
                current = getattr(sys_prefs, attr)
                setattr(sys_prefs, attr, "VULKAN")
                _log(
                    axis,
                    f"ATTACHED prefs.system.{attr} {current!r} -> 'VULKAN'",
                )
                return True
            except (TypeError, ValueError) as ex:
                _log(axis, f"SKIP {attr} refused 'VULKAN': {ex}")
                continue
    _log(
        axis,
        f"SKIP no gpu_backend attr on prefs.system; tried {candidates}",
    )
    return False


def warm_eevee_cache() -> bool:
    """Pre-compile EEVEE-Next shader stages so the first frame is not
    paying cold-shader cost. Returns True if the cache step was issued.
    """
    if bpy is None:
        return False
    axis = "cachewarm"
    scene = bpy.context.scene
    eevee = getattr(scene, "eevee", None)
    if eevee is None:
        _log(axis, "SKIP scene.eevee unavailable")
        return False
    # Probe known shader-cache attrs across 4.x/5.x.
    attempted = []
    for attr, value in (
        ("use_shader_cache", True),
        ("shader_cache", True),
        ("use_taa_reprojection", True),
    ):
        if hasattr(eevee, attr):
            try:
                setattr(eevee, attr, value)
                attempted.append(attr)
            except (TypeError, ValueError):
                pass
    if not attempted:
        _log(axis, "SKIP no eevee shader-cache attr on this build")
        return False
    _log(axis, f"ATTACHED eevee cache attrs: {attempted}")
    return True


# ──────────────────────────────────────────────────────────────────────
#  Section 8.2 — ACES / AgX colour pipeline
# ──────────────────────────────────────────────────────────────────────

def apply_aces_pipeline(prefer_view: str = "AgX") -> bool:
    """Apply the AgX (or fallback ACES) view transform. AgX is the
    Blender 5.1 default and is filmic-superior to the legacy
    'Filmic' transform for production cinematic colour.
    """
    if bpy is None:
        return False
    axis = "aces"
    scene = bpy.context.scene
    vs = getattr(scene, "view_settings", None)
    if vs is None:
        _log(axis, "SKIP scene.view_settings unavailable")
        return False
    # Verify-monday item 2: exact enum spelling. Try the operator's
    # preferred name first, then a sensible fallback chain.
    candidates = (
        prefer_view,
        "AgX",
        "AgX Base Contrast",
        "ACES",
        "Filmic",
    )
    for name in candidates:
        try:
            vs.view_transform = name
            _log(axis, f"ATTACHED view_transform='{name}'")
            return True
        except (TypeError, ValueError):
            continue
    _log(axis, f"SKIP no candidate view_transform accepted: {candidates}")
    return False


# ──────────────────────────────────────────────────────────────────────
#  Section 8.3 — Light Linking + 4.5-stop exposure / colour temp
# ──────────────────────────────────────────────────────────────────────

def link_lights_to_hero_collection(
    hero_collection_name: str | None = None,
) -> int:
    """Configure light linking so each scene light only lights the
    given hero collection. Returns the number of lights linked.

    5.1 exposes light.use_light_linking + light.light_linking_collection
    (per audit Section 8.3.1). On a build without those attrs we log
    SKIP and return 0.
    """
    if bpy is None:
        return 0
    axis = "lightlink"
    if hero_collection_name is None:
        _log(axis, "SKIP no hero collection requested")
        return 0
    coll = bpy.data.collections.get(hero_collection_name)
    if coll is None:
        _log(axis, f"SKIP hero collection '{hero_collection_name}' missing")
        return 0
    n_linked = 0
    for obj in bpy.data.objects:
        if obj.type != "LIGHT":
            continue
        light = obj.data
        if not hasattr(light, "use_light_linking"):
            continue
        try:
            light.use_light_linking = True
            if hasattr(light, "light_linking_collection"):
                light.light_linking_collection = coll
            n_linked += 1
        except (TypeError, ValueError, AttributeError):
            continue
    if n_linked == 0:
        _log(axis, "SKIP no lights accepted light_linking attrs")
    else:
        _log(axis, f"ATTACHED {n_linked} lights -> '{hero_collection_name}'")
    return n_linked


def apply_4_5_light_stops(
    exposure_ev: float = 0.0,
    temperature_k: float | None = None,
    normalize: bool = False,
) -> int:
    """Apply audit Section 8.3.2 direct light-stop controls to every
    light in the scene: light.exposure (EV), light.temperature (K),
    light.normalize (bool). Returns count of lights touched.

    Verify-monday item 7: exact attribute names on EEVEE-Next +
    Cycles light data-blocks.
    """
    if bpy is None:
        return 0
    axis = "lightstops"
    attempted_attrs: set[str] = set()
    n_touched = 0
    for obj in bpy.data.objects:
        if obj.type != "LIGHT":
            continue
        light = obj.data
        touched_here = False
        for attr, value in (
            ("exposure", float(exposure_ev)),
            ("temperature", float(temperature_k) if temperature_k else None),
            ("normalize", bool(normalize)),
        ):
            if value is None:
                continue
            if hasattr(light, attr):
                try:
                    setattr(light, attr, value)
                    attempted_attrs.add(attr)
                    touched_here = True
                except (TypeError, ValueError):
                    continue
        if touched_here:
            n_touched += 1
    if n_touched == 0:
        _log(axis, "SKIP no light.exposure/temperature/normalize on build")
    else:
        _log(axis, f"ATTACHED {n_touched} lights · attrs={sorted(attempted_attrs)}")
    return n_touched


# ──────────────────────────────────────────────────────────────────────
#  Section 8.4 — Multi-scatter SSS Principled BSDF
# ──────────────────────────────────────────────────────────────────────

def make_skin_material(
    name: str,
    base_color: tuple[float, float, float, float],
    sss_radius: tuple[float, float, float] = (1.0, 0.2, 0.1),
):
    """Build a Principled BSDF skin material with multi-scatter SSS
    enabled (audit Section 8.4.2). Returns the new material or None.
    """
    if bpy is None:
        return None
    axis = "sss"
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    # Clear default + insert Principled BSDF + Output
    for node in list(nt.nodes):
        nt.nodes.remove(node)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(bsdf.outputs[0], out.inputs[0])
    try:
        bsdf.inputs["Base Color"].default_value = base_color
    except KeyError:
        pass
    # Subsurface Scaling — Blender 5.1 input name is "Subsurface Weight"
    # but earlier builds used "Subsurface". Try both.
    for in_name in ("Subsurface Weight", "Subsurface"):
        if in_name in bsdf.inputs:
            try:
                bsdf.inputs[in_name].default_value = 0.30
                break
            except (TypeError, ValueError):
                continue
    # Radius RGB
    if "Subsurface Radius" in bsdf.inputs:
        try:
            bsdf.inputs["Subsurface Radius"].default_value = sss_radius
        except (TypeError, ValueError):
            pass
    # Multi-scatter flag — accessible via the underlying node's
    # subsurface_method enum. 'RANDOM_WALK' is the 5.1 multi-scatter
    # path; older builds expose 'PRINCIPLED_RANDOM_WALK'.
    if hasattr(bsdf, "subsurface_method"):
        for candidate in ("RANDOM_WALK", "PRINCIPLED_RANDOM_WALK"):
            try:
                bsdf.subsurface_method = candidate
                _log(axis, f"ATTACHED Principled BSDF subsurface_method={candidate}")
                break
            except (TypeError, ValueError):
                continue
    else:
        _log(axis, "SKIP subsurface_method attr unavailable")
    return mat


# ──────────────────────────────────────────────────────────────────────
#  Section 8.5 — Bundles / GN cinematic spec loader / ARP HUMAN rig
# ──────────────────────────────────────────────────────────────────────

def load_cinematic_spec_bundle_gn(blend_path: Path | str) -> bool:
    """Append a GeometryNodes group named 'cinematic_spec_loader.gn'
    from the given .blend so downstream nodes can feed a typed
    CinematicSpec Bundle into the shot. Returns True on append.

    Verify-monday item 4 + 6 (GN Bundle bl_idnames + Format String
    tokens) — this helper only APPENDS the operator-authored node
    group; the actual typed wiring lives in the .blend asset.
    """
    if bpy is None:
        return False
    axis = "specbundle"
    p = Path(str(blend_path))
    if not p.is_file():
        _log(axis, f"SKIP cinematic_spec_loader blend missing: {p}")
        return False
    try:
        with bpy.data.libraries.load(str(p), link=False) as (df, dt):
            wanted = [
                ng for ng in df.node_groups
                if "cinematic_spec_loader" in ng.lower()
            ]
            if not wanted:
                _log(axis, "SKIP no cinematic_spec_loader node group in blend")
                return False
            dt.node_groups = wanted
        _log(axis, f"ATTACHED node_groups={wanted}")
        return True
    except Exception as ex:  # pragma: no cover — runtime path
        _log(axis, f"SKIP load failed: {ex}")
        return False


def append_arp_human_rig(rig_id: str = "arp_human_default") -> object | None:
    """Append the ARP HUMAN rig template. ARP 3.78.10 exposes
    ARP_OT_append_arp; we try the operator path first and fall back
    to direct addon API.

    Verify-monday item 9: ARP module name after install (recorded
    in P0a manifest).
    """
    if bpy is None:
        return None
    axis = "arp.human"
    # Path 1: operator entry point.
    try:
        op = getattr(bpy.ops, "arp", None)
        if op is not None and hasattr(op, "append_arp"):
            op.append_arp(rig_type="HUMAN")
            _log(axis, "ATTACHED via bpy.ops.arp.append_arp(HUMAN)")
            return bpy.context.object
    except Exception as ex:  # pragma: no cover — runtime path
        _log(axis, f"SKIP bpy.ops.arp.append_arp: {ex}")
    # Path 2: direct module call.
    try:
        import importlib  # noqa: WPS433
        arp_mod = importlib.import_module("auto_rig_pro-master")  # post-3.78.10
        if hasattr(arp_mod, "append_arp"):
            arp_mod.append_arp(rig_type="HUMAN")
            _log(axis, "ATTACHED via direct module append_arp(HUMAN)")
            return bpy.context.object
    except Exception as ex:  # pragma: no cover — runtime path
        _log(axis, f"SKIP direct import failed: {ex}")
    _log(axis, "SKIP ARP HUMAN unavailable — no rig appended")
    return None


# ──────────────────────────────────────────────────────────────────────
#  Section 8.7 — Per-strip Sequencer Compositor Modifier
# ──────────────────────────────────────────────────────────────────────

def apply_sequencer_compositor_modifier(modifier_kind: str = "BRIGHTNESS_CONTRAST") -> int:
    """Attach a compositor modifier to every video strip in the
    sequence editor (audit Section 8.7.1). 5.1 makes this typed and
    per-strip rather than a single global compositor.
    """
    if bpy is None:
        return 0
    axis = "seqmod"
    scene = bpy.context.scene
    seq = getattr(scene, "sequence_editor", None)
    if seq is None or not seq.sequences:
        _log(axis, "SKIP no sequencer strips")
        return 0
    n = 0
    for strip in seq.sequences:
        if not hasattr(strip, "modifiers"):
            continue
        try:
            strip.modifiers.new(name="b51_mod", type=modifier_kind)
            n += 1
        except (TypeError, ValueError):
            continue
    _log(axis, f"{'ATTACHED' if n else 'SKIP'} sequencer modifiers added: {n}")
    return n


# ──────────────────────────────────────────────────────────────────────
#  Section 8.8.1 — Path Template render output
# ──────────────────────────────────────────────────────────────────────

def render_path_template(
    raw_template: str,
    *,
    job_id: str = "job",
    scene_name: str = "scene",
    stage_id: str = "stage",
    seed: int = 0,
) -> str:
    """Resolve a 5.1 Path Template render output. Tokens supported:
    {job_id}, {scene_name}, {stage_id}, {seed}, plus standard Blender
    {blend_name}, {scene} that 5.1 expands internally.

    Verify-monday item 6: Format String tokens — for filesystem paths
    we resolve our own tokens here and let Blender expand its own.
    """
    if bpy is None:
        return raw_template
    axis = "pathtpl"
    resolved = (raw_template
        .replace("{job_id}", str(job_id))
        .replace("{scene_name}", str(scene_name))
        .replace("{stage_id}", str(stage_id))
        .replace("{seed}", str(seed))
    )
    _log(axis, f"resolved '{raw_template}' -> '{resolved}'")
    return resolved


# ──────────────────────────────────────────────────────────────────────
#  Boot summary helper — every script logs a single line at top
# ──────────────────────────────────────────────────────────────────────

def boot_banner(script_name: str) -> None:
    if bpy is None:
        return
    _log(
        "boot",
        f"{script_name} on Blender {bpy.app.version_string} "
        f"py={sys.version_info.major}.{sys.version_info.minor}"
        f" pid={os.getpid()}",
    )
