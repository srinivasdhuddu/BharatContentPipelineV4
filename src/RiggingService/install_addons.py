# Cinema OS A.5 — Auto-Rig Pro addon installer.
#
# Run inside Blender:  blender -b --python install_addons.py -- /addons
# Walks the addons directory and installs every *.zip via the official
# bpy.ops.preferences.addon_install() flow. Module names are derived from the
# zip filename (lowercased, version stripped). Idempotent: addon_install with
# overwrite=True is the standard re-run behaviour, addon_enable is no-op when
# already enabled.

import os
import re
import sys
import bpy

# Mapping zip-name-prefix -> (module_name, friendly_name).
# Module names are what Blender registers internally; ARP's docs call these
# out explicitly.
KNOWN_ADDONS = {
    "auto_rig_pro": ("auto_rig_pro-master", "Auto-Rig Pro"),
    "rig_tools":    ("rig_tools",           "Rig Tools (ARP runtime)"),
    "ai_linux":     ("auto_rig_pro_AI",     "Auto-Rig Pro Smart AI (Linux)"),
    "proxy_picker": ("proxy_picker",        "Proxy Picker"),
}


def resolve_addon(zip_name: str):
    base = re.sub(r"[_\-]?\d.*$", "", zip_name).lower()
    return KNOWN_ADDONS.get(base, (base, base))


def main():
    if "--" not in sys.argv:
        print("usage: blender -b --python install_addons.py -- /addons")
        return 2
    addons_dir = sys.argv[sys.argv.index("--") + 1]
    if not os.path.isdir(addons_dir):
        print(f"[install_addons] addons dir not found: {addons_dir}")
        return 1

    zips = sorted(f for f in os.listdir(addons_dir) if f.lower().endswith(".zip"))
    if not zips:
        print(f"[install_addons] no .zip files in {addons_dir}")
        return 1

    print(f"[install_addons] found {len(zips)} zip(s) in {addons_dir}")
    failures = []
    for z in zips:
        path = os.path.join(addons_dir, z)
        stem = os.path.splitext(z)[0]
        module, friendly = resolve_addon(stem)
        print(f"[install_addons] installing {z}  ->  module={module}  ({friendly})")
        try:
            bpy.ops.preferences.addon_install(filepath=path, overwrite=True)
        except Exception as ex:                                              # noqa: BLE001
            print(f"[install_addons]   install failed for {z}: {ex}")
            failures.append((z, str(ex)))
            continue
        try:
            bpy.ops.preferences.addon_enable(module=module)
            print(f"[install_addons]   enabled module: {module}")
        except Exception as ex:                                              # noqa: BLE001
            # Some bundles register under a different module name internally
            # (older versions). Try a heuristic search.
            candidates = [m.module for m in bpy.context.preferences.addons]
            print(f"[install_addons]   addon_enable({module}) failed: {ex}; "
                  f"currently registered: {candidates}")
            for cand in candidates:
                if module.split("-")[0] in cand or cand in module:
                    try:
                        bpy.ops.preferences.addon_enable(module=cand)
                        print(f"[install_addons]   enabled (fallback): {cand}")
                        break
                    except Exception:                                        # noqa: BLE001
                        pass
            else:
                failures.append((z, f"could not enable module {module}"))

    bpy.ops.wm.save_userpref()
    print("[install_addons] saved user prefs.")
    if failures:
        print(f"[install_addons] {len(failures)} addon(s) had problems:")
        for z, err in failures:
            print(f"  - {z}: {err}")
        # Don't fail hard: ARP can still work if proxy_picker fails to enable.
    print("[install_addons] done.")
    return 0


if __name__ == "__main__":
    sys.exit(main() or 0)
