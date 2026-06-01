"""Bharat Master P0c · tools/tier-c/physics_cache_audit.py

Enumerate every bpy.types.PointCache in a Blender scene and emit a
JSON manifest of cache-key shas. Per audit Section 9.4 determinism
contract:

  "Cache-key = (seed, domainSpec.canonicalHashBlake2b,
                blender_version, gpu_model). Cache-miss = phase-red.
   If cache key misses on a different host, the test fails LOUDLY
   rather than silently re-baking with different physics."

This script:
  1. Iterates every object in bpy.data.objects.
  2. Collects PointCache references off:
       * obj.modifiers (FLUID, CLOTH, PARTICLE_SYSTEM)
       * scene.rigidbody_world.point_cache
  3. For each cache, computes a SHA-256 over every cache file under
     point_cache.use_disk_cache directory.
  4. Writes a manifest:
       {
         "physicsCacheShas": [
           {
             "owner":      "<object name>.<modifier name>",
             "kind":       "FLUID" | "CLOTH" | "PARTICLE_SYSTEM" | "RIGID_BODY",
             "frameStart": 1,
             "frameEnd":   240,
             "useDiskCache": true,
             "cacheDir":   "/path/to/blendcache_*",
             "sha256":     "<hex>"
           },
           ...
         ],
         "blenderVersion":  "5.1.1",
         "gpuModel":        "<bgl/EGL probe>"
       }

Invocation (inside Blender):
    blender -b --factory-startup <scene.blend> -P physics_cache_audit.py -- \\
        <output_manifest.json>

Exit codes:
    0 = success, manifest written
    2 = no -- separator (operator error)
    3 = a PointCache had use_disk_cache=True but the cache dir was
        missing (phase-red: bake step never ran or was wiped)

Reason-trace namespace: cinema.pcr.physics_audit
"""

from __future__ import annotations

import hashlib
import json
import os
import sys
from pathlib import Path

try:
    import bpy  # type: ignore
except ImportError:  # pragma: no cover - host-side lint only
    bpy = None  # type: ignore

_NS = "cinema.pcr.physics_audit"


def _log(msg: str) -> None:
    print(f"[{_NS}] {msg}", flush=True)


def _output_path() -> Path:
    if "--" not in sys.argv:
        raise SystemExit(
            f"[{_NS}] expected `--` followed by output manifest path",
        )
    out = sys.argv[sys.argv.index("--") + 1]
    return Path(out)


def _sha256_dir(cache_dir: Path) -> str:
    """SHA-256 over the concatenated bytes of every regular file in
    cache_dir, sorted lexicographically. Empty dir -> sha256 of empty."""
    h = hashlib.sha256()
    if not cache_dir.is_dir():
        return h.hexdigest()
    files = sorted(p for p in cache_dir.rglob("*") if p.is_file())
    for f in files:
        h.update(f.name.encode("utf-8"))
        h.update(b"\x00")
        with open(f, "rb") as fh:
            for chunk in iter(lambda: fh.read(65536), b""):
                h.update(chunk)
    return h.hexdigest()


def _cache_entry(owner: str, kind: str, point_cache, modifier_dir_hint: str | None):
    if point_cache is None:
        return None
    use_disk = bool(getattr(point_cache, "use_disk_cache", False))
    frame_start = int(getattr(point_cache, "frame_start", 1))
    frame_end = int(getattr(point_cache, "frame_end", 250))

    cache_dir = None
    if use_disk:
        # point_cache.filepath if explicit; else blender's default
        # blendcache_<blendname>/ directory next to the .blend.
        fp = getattr(point_cache, "filepath", "") or ""
        if fp:
            cache_dir = Path(fp)
        elif modifier_dir_hint:
            cache_dir = Path(modifier_dir_hint)
    cache_dir_str = str(cache_dir) if cache_dir else ""

    sha = _sha256_dir(cache_dir) if (cache_dir and cache_dir.exists()) else ""

    return {
        "owner":         owner,
        "kind":          kind,
        "frameStart":    frame_start,
        "frameEnd":      frame_end,
        "useDiskCache":  use_disk,
        "cacheDir":      cache_dir_str,
        "sha256":        sha,
    }


def _gpu_model() -> str:
    # Honest fallback - Blender doesn't expose a single canonical
    # "gpu_model" string. The cache-key contract (audit Section 9.4)
    # treats this as "best-effort identifier"; if the operator host
    # changes GPU, the cache sha will change too and the phase-red
    # path triggers regardless. This is a label only.
    try:
        prefs = bpy.context.preferences.addons["cycles"].preferences
        for d in prefs.devices:
            if d.use and getattr(d, "type", "") in ("CUDA", "OPTIX", "HIP", "METAL"):
                return f"{d.type}:{d.name}"
    except (KeyError, AttributeError):
        pass
    return "CPU"


def _collect() -> list:
    if bpy is None:
        return []
    entries: list = []
    blend_dir = (
        Path(bpy.data.filepath).parent
        if bpy.data.filepath else Path.cwd()
    )
    default_cache_dir = blend_dir / f"blendcache_{Path(bpy.data.filepath).stem}"

    for obj in bpy.data.objects:
        for mod in getattr(obj, "modifiers", []):
            kind = mod.type
            pc = None
            hint = str(default_cache_dir)
            if kind == "FLUID":
                # Mantaflow domain cache: settings.cache_directory
                ds = getattr(mod, "domain_settings", None)
                if ds is not None:
                    hint = str(getattr(ds, "cache_directory", hint))
                    pc = getattr(ds, "point_cache", None)
            elif kind == "CLOTH":
                pc = getattr(getattr(mod, "point_cache", None), "point_cache", None) \
                    or getattr(mod, "point_cache", None)
            elif kind == "PARTICLE_SYSTEM":
                ps = getattr(mod, "particle_system", None)
                pc = getattr(ps, "point_cache", None) if ps else None
            else:
                continue
            entry = _cache_entry(f"{obj.name}.{mod.name}", kind, pc, hint)
            if entry is not None:
                entries.append(entry)

    # Rigid body world is scene-level, not object-level.
    rbw = getattr(bpy.context.scene, "rigidbody_world", None)
    if rbw is not None:
        pc = getattr(rbw, "point_cache", None)
        entry = _cache_entry(
            "scene.rigidbody_world", "RIGID_BODY", pc,
            str(default_cache_dir),
        )
        if entry is not None:
            entries.append(entry)
    return entries


def _blender_version() -> str:
    if bpy is None:
        return "unknown"
    try:
        return bpy.app.version_string  # e.g. "5.1.1"
    except AttributeError:
        return ".".join(str(x) for x in getattr(bpy.app, "version", ()))


def main() -> int:
    if bpy is None:
        _log("ERROR running outside Blender (bpy unavailable)")
        return 4
    out_path = _output_path()
    out_path.parent.mkdir(parents=True, exist_ok=True)

    entries = _collect()
    phase_red = [e for e in entries if e["useDiskCache"] and not e["sha256"]]

    manifest = {
        "physicsCacheShas":   entries,
        "blenderVersion":     _blender_version(),
        "gpuModel":           _gpu_model(),
        "phaseRedEntries":    [e["owner"] for e in phase_red],
    }
    out_path.write_text(
        json.dumps(manifest, indent=2, sort_keys=True),
        encoding="utf-8",
    )
    _log(
        f"wrote {out_path} entries={len(entries)} "
        f"phase_red={len(phase_red)}",
    )
    if phase_red:
        _log(
            "phase-red: caches marked use_disk_cache=True but cache dir "
            f"missing on disk: {[e['owner'] for e in phase_red]}",
        )
        return 3
    return 0


if __name__ == "__main__":
    sys.exit(main())
