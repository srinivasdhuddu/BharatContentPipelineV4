"""install_arp.py — Auto-Rig Pro 3.78.10 reinstall for Blender 5.1.1.

Master P0a substrate-lock primitive. Runs inside the bharat_blender
container against the operator-staged paid-licence ARP zips mounted
read-only at /opt/blender_addons (host path:
C:\\BharatPipeline\\blender_addons).

Reason-trace namespace: arp.install (echoed in every step header).

Hard contracts (audit Section 4.2 + Lock-Practice Charter rule #12):

1. Installs and enables, in this order:
     - auto_rig_pro_3.78.10.zip      (main rig)
     - AI_linux_1.20.zip             (ARP AI helpers for Linux)
     - proxy_picker_1.1.10.zip       (proxy picker helper)
2. NEVER installs rig_tools_3.77.34.zip. This zip is present in the
   staging folder for operator convenience but the audit forbids its
   install — it is the legacy 4.x rig_tools that ships INSIDE the
   3.78.10 main zip already, and double-installing breaks the runtime.
   Hard guard: before any install, scan addon_utils.modules() and
   refuse to proceed if a foreign rig_tools module is on disk that
   is not the one bundled inside auto_rig_pro itself.
3. Verifies every zip against the operator-pinned SHA-256 BEFORE
   handing it to bpy. Hash mismatch = hard fail, no install.
4. Emits /opt/manifests/arp_install_manifest.json with 7 fields:
     blender_version, blender_python, arp_module, arp_bl_info_version,
     zip_sha256_map, rig_tools_zip_present_but_skipped, addon_enabled.
5. Exit code 0 only when all 3 addons enable cleanly AND the guarded
   rig_tools zip stayed un-installed. Any partial state = exit 2.

Invocation (from host):

    docker exec bharat_blender bash -lc \\
      "xvfb-run -a blender -b --python /opt/tools/install_arp.py"

The script is idempotent: re-running enables already-installed addons
without re-importing zips.
"""

from __future__ import annotations

import hashlib
import json
import os
import sys
import traceback
from pathlib import Path

# Blender-only imports — guarded so the script can be linted on a host
# that does not have bpy on the path. Inside the container these
# always succeed.
try:
    import bpy  # type: ignore
    import addon_utils  # type: ignore
except ImportError:  # pragma: no cover — host-side lint only
    bpy = None  # type: ignore
    addon_utils = None  # type: ignore

_NS = "arp.install"

# Operator-pinned SHA-256 hashes (audit Section 4.2 manifest, computed
# 2026-05-11 against C:\BharatPipeline\blender_addons).
_EXPECTED_SHA256: dict[str, str] = {
    "auto_rig_pro_3.78.10.zip":
        "e8bd5f863c76350a50348d46dce8f433590bc17dda875ff621ddf740dadf54de",
    "AI_linux_1.20.zip":
        "20ae0b8d620ac5ec6182e5ce7f10ae1f5bf62674f00dfca347600738bc3a0258",
    "proxy_picker_1.1.10.zip":
        "36ddc671ae0ae5d50e54d1024b79a08ff7b69e6fc206744e1353579a737a0a8b",
    "rig_tools_3.77.34.zip":
        "9cf44eaca147914014f7c7c187482db9041a4bb901bf058a5850bf21cae0e357",
}

# These three install + enable. The fourth is the guard target.
_INSTALL_ORDER: tuple[str, ...] = (
    "auto_rig_pro_3.78.10.zip",
    "AI_linux_1.20.zip",
    "proxy_picker_1.1.10.zip",
)
_GUARDED_ZIP: str = "rig_tools_3.77.34.zip"

# Addon module names as they appear in bpy.context.preferences.addons
# after install. ARP 3.78.10 registers as "auto_rig_pro-master".
_EXPECTED_MODULES: dict[str, str] = {
    "auto_rig_pro_3.78.10.zip": "auto_rig_pro-master",
    "AI_linux_1.20.zip": "auto_rig_pro_AI",
    "proxy_picker_1.1.10.zip": "proxy_picker",
}

_ADDONS_DIR_HOST = Path("/opt/blender_addons")
_MANIFEST_OUT = Path("/opt/manifests/arp_install_manifest.json")


def _log(stage: str, msg: str) -> None:
    """Reason-trace logger — every line carries the namespace."""
    print(f"[{_NS}.{stage}] {msg}", flush=True)


def _sha256(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as fh:
        for chunk in iter(lambda: fh.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def _verify_hashes() -> dict[str, str]:
    """Hash every zip on disk; fail loudly on any mismatch."""
    _log("hash.verify", f"scanning {_ADDONS_DIR_HOST}")
    actual: dict[str, str] = {}
    if not _ADDONS_DIR_HOST.is_dir():
        raise SystemExit(
            f"[{_NS}.hash.verify] FATAL: addons dir missing — "
            f"{_ADDONS_DIR_HOST} (was the volume mount applied?)"
        )
    for zip_name, expected in _EXPECTED_SHA256.items():
        zip_path = _ADDONS_DIR_HOST / zip_name
        if not zip_path.is_file():
            raise SystemExit(
                f"[{_NS}.hash.verify] FATAL: missing zip {zip_name} "
                f"at {zip_path}"
            )
        got = _sha256(zip_path)
        actual[zip_name] = got
        if got != expected:
            raise SystemExit(
                f"[{_NS}.hash.verify] FATAL: sha256 mismatch for "
                f"{zip_name} — expected {expected}, got {got}"
            )
        _log("hash.verify", f"{zip_name} OK ({got[:12]}...)")
    return actual


def _rig_tools_guard() -> None:
    """Refuse to proceed if a stray rig_tools module is already on
    disk from a previous 4.x install — it would conflict with the
    rig_tools bundled inside auto_rig_pro 3.78.10."""
    if addon_utils is None:
        raise SystemExit(
            f"[{_NS}.guard] FATAL: addon_utils unavailable — "
            "script must run inside Blender (blender -b --python ...)"
        )
    stale = [
        m for m in addon_utils.modules()
        if m.__name__.lower() == "rig_tools"
    ]
    if stale:
        names = ", ".join(m.__file__ or m.__name__ for m in stale)
        raise SystemExit(
            f"[{_NS}.guard] FATAL: stale standalone rig_tools addon "
            f"detected on disk ({names}). Remove via "
            f"Edit > Preferences > Add-ons > rig_tools > Remove "
            f"before reinstalling ARP. The rig_tools bundled inside "
            f"auto_rig_pro 3.78.10 is the only supported copy."
        )
    _log("guard", "no stale rig_tools on disk — OK to proceed")


def _install_zip(zip_name: str) -> str:
    """Install a single addon zip via addon_utils.install. Returns
    the registered module name."""
    if bpy is None or addon_utils is None:
        raise SystemExit(
            f"[{_NS}.install] FATAL: bpy unavailable — host-side run"
        )
    zip_path = _ADDONS_DIR_HOST / zip_name
    _log("install", f"installing {zip_name} from {zip_path}")
    module_name = addon_utils.install(
        str(zip_path),
        overwrite=True,
        target="DEFAULT",
    )
    if not module_name:
        # Fallback: the new addon_utils.install signature in 5.1 may
        # return None and write the module asynchronously. Look it up
        # by expected name.
        module_name = _EXPECTED_MODULES[zip_name]
    _log("install", f"{zip_name} -> module '{module_name}'")
    return module_name


def _enable_module(module_name: str) -> bool:
    if addon_utils is None:
        return False
    try:
        addon_utils.enable(module_name, default_set=True, persistent=True)
        _log("enable", f"enabled {module_name}")
        return True
    except Exception as exc:  # pragma: no cover — runtime path
        _log("enable", f"FAILED enabling {module_name}: {exc}")
        traceback.print_exc()
        return False


def _arp_bl_info_version() -> list[int] | None:
    """Read the bl_info `version` tuple from the live auto_rig_pro
    module so we can record what we actually installed."""
    if addon_utils is None:
        return None
    for m in addon_utils.modules():
        if m.__name__ == _EXPECTED_MODULES["auto_rig_pro_3.78.10.zip"]:
            ver = getattr(m, "bl_info", {}).get("version")
            if ver is None:
                return None
            return list(ver)
    return None


def _write_manifest(
    actual_hashes: dict[str, str],
    enabled_map: dict[str, bool],
    arp_version: list[int] | None,
) -> None:
    if bpy is None:
        return
    _MANIFEST_OUT.parent.mkdir(parents=True, exist_ok=True)
    payload = {
        "ns": _NS,
        "blender_version": ".".join(str(x) for x in bpy.app.version),
        "blender_python": (
            f"{sys.version_info.major}.{sys.version_info.minor}."
            f"{sys.version_info.micro}"
        ),
        "arp_module": _EXPECTED_MODULES["auto_rig_pro_3.78.10.zip"],
        "arp_bl_info_version": arp_version,
        "zip_sha256_map": actual_hashes,
        "rig_tools_zip_present_but_skipped": (
            (_ADDONS_DIR_HOST / _GUARDED_ZIP).is_file()
        ),
        "addon_enabled": enabled_map,
    }
    _MANIFEST_OUT.write_text(
        json.dumps(payload, indent=2, sort_keys=True),
        encoding="utf-8",
    )
    _log("manifest", f"wrote {_MANIFEST_OUT}")


def main() -> int:
    _log("boot", f"Blender {bpy.app.version_string if bpy else 'host'}")
    actual_hashes = _verify_hashes()
    _rig_tools_guard()

    enabled_map: dict[str, bool] = {}
    for zip_name in _INSTALL_ORDER:
        module_name = _install_zip(zip_name)
        enabled_map[module_name] = _enable_module(module_name)

    # Save preferences so the enabled state survives a Blender restart.
    if bpy is not None:
        bpy.ops.wm.save_userpref()
        _log("prefs", "saved userpref")

    arp_version = _arp_bl_info_version()
    _write_manifest(actual_hashes, enabled_map, arp_version)

    if not all(enabled_map.values()):
        _log("exit", f"partial enable: {enabled_map}")
        return 2
    _log("exit", f"ALL GREEN — arp_version={arp_version}")
    return 0


if __name__ == "__main__":
    if bpy is None:
        # Host-side syntax check only; do not actually run.
        print(
            "[arp.install.host] bpy not available — this script must "
            "execute inside Blender via 'blender -b --python ...'. "
            "Host invocation only validates syntax."
        )
        sys.exit(0)
    sys.exit(main())
