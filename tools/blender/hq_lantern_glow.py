"""The light in the paper lanterns: how bright every spot of the paper is with a bulb hanging inside.

    tools\\blender.cmd -b --factory-startup --python-exit-code 1 --python tools/blender/hq_lantern_glow.py

Their glow was the colour of the paper itself, the same everywhere, wood included, and they looked like lit plastic. Here the paper
is brightest and palest beside the bulb, falls off to a deep colour at both ends, and the hoops stay dark.
Writes T_Env_HqHomeC_E.jpg and, for the dyed ones, T_Env_HqHomeC_E_B.jpg beside the sheets; LevelDress.Shining takes them.
"""
import os

import bpy
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
MESHES = os.path.join(ROOT, "Assets", "GameZombie", "Art", "Environment", "HQ", "MS_Env_Hq_%s.fbx")
SHEET = os.path.join(ROOT, "Assets", "GameZombie", "Art", "Textures", "HQ", "T_Env_HqHomeC_%s.jpg")
SIZE = 2048
# How deep under its hook the bulb of a lantern hangs, the middle of its paper, and how far the paper goes up and down from there.
BULBS = {"LanternRound": (.42, .115), "LanternPaper": (.375, .345)}


def linear(a):
    return np.where(a <= .04045, a / 12.92, ((a + .055) / 1.055) ** 2.4)


def srgb(a):
    return np.where(a <= .0031308, a * 12.92, 1.055 * np.maximum(a, 0) ** (1 / 2.4) - .055)


def light_of(name, size):
    """For every texel of the sheet how much light of the bulb falls on the inside there, 1 at the nearest spot; -1 where no lantern is."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=MESHES % name)
    ob = next(o for o in bpy.context.scene.objects if o.type == "MESH" and o.name.endswith("LOD0"))
    me = ob.data
    me.calc_loop_triangles()
    turn = np.array(ob.matrix_world)
    at = np.array([v.co[:] for v in me.vertices]) @ turn[:3, :3].T + turn[:3, 3] - (0, 0, -BULBS[name][0])
    way = np.array([v.normal[:] for v in me.vertices]) @ np.linalg.inv(turn[:3, :3])
    way /= np.maximum(np.linalg.norm(way, axis=1, keepdims=True), 1e-9)
    uv = np.array([c.uv[:] for c in me.uv_layers[0].data])
    out = np.full((size, size), -1, np.float32)
    radius = np.hypot(at[:, 0], at[:, 1]).max()
    for t in me.loop_triangles:
        p = uv[list(t.loops)] * size - .5
        # A texel more all round, or the smaller pictures of the sheet draw in what is beside it.
        low, high = np.floor(p.min(0)).astype(int) - 2, np.ceil(p.max(0)).astype(int) + 3
        x, y = np.meshgrid(np.arange(low[0], high[0]), np.arange(low[1], high[1]))
        (ax, ay), (bx, by), (cx, cy) = p
        whole = (bx - ax) * (cy - ay) - (cx - ax) * (by - ay)
        if abs(whole) < 1e-9:
            continue
        b = ((x - ax) * (cy - ay) - (cx - ax) * (y - ay)) / whole
        c = ((bx - ax) * (y - ay) - (x - ax) * (by - ay)) / whole
        weights = np.stack([1 - b - c, b, c])
        edge = 2.5 / max(np.sqrt(abs(whole)), 1)
        k = (weights.min(0) >= -edge) & (x >= 0) & (y >= 0) & (x < size) & (y < size)
        if not k.any():
            continue
        w = np.clip(weights[:, k], 0, 1)
        w /= w.sum(0)
        spot, n = w.T @ at[list(t.vertices)], w.T @ way[list(t.vertices)]
        far = np.linalg.norm(spot, axis=1)
        # Hoops and wood look any way; the paper looks away from the bulb.
        facing = np.clip(np.abs((spot * n).sum(1)) / np.maximum(far * np.linalg.norm(n, axis=1), 1e-9), 0, 1)
        # The wooden collars keep it from the paper right beside them.
        collar = np.clip((BULBS[name][1] - np.abs(spot[:, 2])) / .055, 0, 1)
        light = np.minimum(facing * (radius / np.maximum(far, 1e-3)) ** 2, 1) * (.3 + .7 * collar)
        inside = weights[:, k].min(0) >= 0
        row, column = y[k], x[k]
        old = out[row, column]
        out[row, column] = np.where(inside | (old < 0), light, old)
    return out


def load(path, size):
    image = bpy.data.images.load(path)
    image.colorspace_settings.name = "Non-Color"
    if image.size[0] != size:
        image.scale(size, size)
    a = np.empty(size * size * 4, np.float32)
    image.pixels.foreach_get(a)
    return a.reshape(size, size, 4)[..., :3]


def blurred(a, steps):
    for _ in range(steps):
        for axis in (0, 1):
            a = (np.roll(a, 1, axis) + 2 * a + np.roll(a, -1, axis)) / 4
    return a


def main():
    lights = [light_of(name, SIZE) for name in BULBS]
    first = None
    for sheet, target in (("BC", "E"), ("BC_B", "E_B")):
        color = linear(load(SHEET % sheet, SIZE))
        high, low = color.max(2), color.min(2)
        strong = np.clip(((high - low) / np.maximum(high, 1e-4) - .72) / .12, 0, 1) * np.clip((high - .08) / .05, 0, 1)
        # The wood is the same on both sheets, and only on the red one its colour tells it from the paper.
        first = strong if first is None else first
        glow = np.zeros_like(color)
        for light in lights:
            k = light >= 0
            near = np.clip(light, 0, 1)[..., None]
            hue = color / np.maximum(high, 1e-4)[..., None]
            # Light that comes straight through is paler than what has gone to and fro in the paper.
            through = hue ** (1.2 - .5 * near)
            tone = color.mean(2)
            hoops = np.clip((tone / np.maximum(blurred(tone, 24), 1e-4)), 0, 1.15)[..., None] ** 2
            # A quarter is what the paper throws about inside.
            glow = np.where(k[..., None], through * (.22 + .78 * near) * hoops * first[..., None] / 1.33, glow)
        print("GLOW", target, "share of the sheet %.4f" % (glow.max(2) > .02).mean(), "brightest", glow.max((0, 1)).round(3))
        image = bpy.data.images.new("glow", SIZE, SIZE, alpha=False)
        image.colorspace_settings.name = "Non-Color"
        image.pixels.foreach_set(np.dstack([srgb(np.clip(glow, 0, 1)), np.ones((SIZE, SIZE))]).astype(np.float32).ravel())
        image.file_format, image.filepath_raw = "JPEG", SHEET % target
        image.save(quality=93)


main()
