"""Converts the EXR normal/roughness/metal maps of the Poly Haven props to PNG (only Blender can read DWAA here).

    tools\\blender.cmd -b --factory-startup --python tools\\blender\\env_exr.py
Output: .tmp/env-work/exr/<asset>/<map>.png, 1024 px, raw values (no colour transform).
"""
import glob, os
import bpy
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
SRC = os.path.join(ROOT, ".tmp", "asset-staging", "extracted", "polyhaven")
OUT = os.path.join(ROOT, ".tmp", "env-work", "exr")
ASSETS = ["cardboard_box_01", "mounted_fluorescent_lights", "painted_wooden_table", "plastic_crate_02", "plastic_crate_03",
          "plastic_monobloc_chair_01", "propane_tank", "rollershutter_door", "trashbag"]
SIZE = 1024

bpy.context.scene.view_settings.view_transform = "Raw"
for asset in ASSETS:
    os.makedirs(os.path.join(OUT, asset), exist_ok=True)
    for path in glob.glob(os.path.join(SRC, asset, "textures", "*.exr")):
        img = bpy.data.images.load(path)
        img.colorspace_settings.name = "Non-Color"
        w, h = img.size
        px = np.empty(w * h * img.channels, np.float32)
        img.pixels.foreach_get(px)
        px = px.reshape(h, w, img.channels)
        k = max(1, w // SIZE)
        px = px[: h // k * k, : w // k * k].reshape(h // k, k, w // k, k, img.channels).mean((1, 3))
        rgba = np.ones((px.shape[0], px.shape[1], 4), np.float32)
        rgba[..., :3] = px[..., :3] if px.shape[2] >= 3 else px[..., :1]
        out = bpy.data.images.new("o", px.shape[1], px.shape[0], alpha=False)
        out.colorspace_settings.name = "Non-Color"
        out.pixels.foreach_set(np.clip(rgba, 0, 1).ravel())
        out.filepath_raw = os.path.join(OUT, asset, os.path.basename(path)[:-4].replace("_2k", "") + ".png")
        out.file_format = "PNG"
        out.save()
        print("EXR", os.path.basename(out.filepath_raw), w, img.channels, float(px.min()), float(px.max()))
        bpy.data.images.remove(img); bpy.data.images.remove(out)
