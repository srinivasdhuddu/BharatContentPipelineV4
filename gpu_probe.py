import bpy
prefs = bpy.context.preferences.addons["cycles"].preferences
for backend in ("CUDA","OPTIX"):
    try:
        prefs.compute_device_type = backend
    except TypeError as e:
        print(f"backend {backend}: TypeError {e}"); continue
    try:
        prefs.refresh_devices()
    except Exception as e:
        print(f"backend {backend}: refresh failed {e}")
    devs = [(d.name,d.type,d.use) for d in prefs.devices]
    print(f"backend {backend}: devices = {devs}")