"""Last hand on two sheets that a player has before the eyes all the time. Plain Python, no Blender:

    python -I tools/blender/weapon_polish.py [--out <folder>]

Shotgun: the steel of the new sights (_sights.py) is painted into the only free corner of the sheet, and the wood gets the
brown of walnut: the orange of the source burns out under the street lamps. Arms: gloves and sleeves become a quarter darker,
seams, folds and wear stand out more. Always starts from the sheets of weapon_build.py and arms_build.py in .tmp.
"""
import argparse
import os

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SOURCE = os.path.join(ROOT, ".tmp", "asset-staging", "processed", "weapons")
Image.MAX_IMAGE_PIXELS = None


def load(name, kind):
    return np.array(Image.open(os.path.join(SOURCE, name, f"T_{name}_{kind}.png")))


def save(a, out, name, kind):
    folder = os.path.join(out, name)
    os.makedirs(folder, exist_ok=True)
    Image.fromarray(a).save(os.path.join(folder, f"T_{name}_{kind}.png"), compress_level=4)
    print("saved", name, kind, a.shape, flush=True)


def noise(shape, sizes, seed):
    """Soft spots of several sizes in pixels, mean 0, about -1 to 1."""
    r = np.random.default_rng(seed)
    out = sum(ndimage.gaussian_filter(r.standard_normal(shape), s, mode="wrap") * s for s in sizes)
    return out / np.abs(out).max()


def sights(color, surface, normal):
    """The free corner: x 3812 to 4068, y 3836 to 4028. Places and scales as in _sights.py (FACE, DARK, BARE, WHITE)."""
    def put(x0, y0, x1, y1, rgb, metal, occlusion, smooth):
        for k in range(3):
            color[y0:y1, x0:x1, k] = np.clip(rgb[..., k], 0, 255)
        for k, v in enumerate((metal, occlusion, 0, smooth)):
            surface[y0:y1, x0:x1, k] = np.clip(np.broadcast_to(np.asarray(v, float), (y1 - y0, x1 - x0)) * 255, 0, 255)
        normal[y0:y1, x0:x1] = (128, 128, 255)
    y, x = np.mgrid[3836:4028, 3812:3948]
    mm_x, mm_y = np.abs(x + .5 - 3880) / 8.192, (3932 - y - .5) / 8.192 + 79.0  # millimetres in the space of the gun
    grain, spots = noise(x.shape, (.7,), 1), noise(x.shape, (2, 5, 11), 2)
    # Distance to the edges of the leaf: outer side, top, notch and its bottom.
    edge = np.minimum(np.abs(6.8 - mm_x), np.abs(90.0 - mm_y))
    edge = np.minimum(edge, np.where(mm_y > 81.2, np.abs(mm_x - 3.7), np.hypot(np.maximum(mm_x - 3.7, 0), 81.2 - mm_y)))
    worn = np.clip(1.25 - edge / .34 + spots * .9, 0, 1) ** 1.5
    lines = .5 + .5 * np.cos(mm_y * 2 * np.pi / .8)  # cut across against glare
    base = 66 + 9 * grain + 12 * spots + 15 * (lines - .5) + 14 * np.clip((mm_y - 78) / 12, 0, 1)
    tone = base * (1 - worn) + (158 + 22 * grain) * worn
    put(3812, 3836, 3948, 4028, tone[..., None] * (1.0, .985, .95), .15 + .55 * worn, .82 + .18 * np.clip((mm_y - 76) / 8, 0, 1), .34 + .18 * worn + .05 * grain)
    y, x = np.mgrid[3836:3932, 3948:4068]
    grain, spots = noise(x.shape, (.7,), 3), noise(x.shape, (2, 6), 4)
    bare = (x >= 4008).astype(float)
    put(3948, 3836, 4068, 3932, ((68 + 7 * grain + 11 * spots) * (1 - bare) + (142 + 14 * grain + 20 * spots) * bare)[..., None] * (1.0, .985, .95),
        .15 + .35 * bare, 1, .36 + .16 * bare + .05 * grain)
    y, x = np.mgrid[3932:4028, 3948:4068]
    r = np.hypot(x + .5 - 4008, y + .5 - 3982) / 8.192
    grain = noise(x.shape, (1.5, 4), 5)
    rim = np.clip((r - 1.45) / .35, 0, 1)
    put(3948, 3932, 4068, 4028, ((236 + 8 * grain) * (1 - rim) + 120 * rim)[..., None] * (1.0, .985, .93), 0, 1, .4)


def walnut(color):
    """The sheets of wood lie in the lower left. Only what is orange is stained; the pale scratches stay a little lighter."""
    area = color[2280:4096, 0:1900].astype(np.float32)
    orange = area[..., 0] - area[..., 2]
    share = ndimage.gaussian_filter(np.clip((orange - 28) / 30, 0, 1), 1.2)[..., None]
    grey = area.mean(2, keepdims=True)
    soft = ndimage.uniform_filter(grey[..., 0], 61)[..., None]
    stained = (area * .80 + grey * .20) * (.62, .57, .55) + (grey - soft) * .22
    color[2280:4096, 0:1900] = np.clip(area * (1 - share) + stained * share, 0, 255)


def gloves(color, surface):
    c = color.astype(np.float32)
    grey = c.mean(2)
    # Skin is light and red; leather, seams and cloth are not. Nails and pale skin lie inside the skin.
    skin = ndimage.gaussian_filter(((c[..., 0] > 142) & (c[..., 0] - c[..., 2] > 34)).astype(np.float32), 3)
    skin = ndimage.gaussian_filter(ndimage.binary_closing(skin > .5, iterations=9).astype(np.float32), 1.5)
    # Cloth of the sleeve: the big dark piece in the middle of the sheet.
    side = c.shape[0]
    y, x = np.mgrid[0:side, 0:side] / side
    sleeve = ndimage.gaussian_filter(((x > .08) & (x < .66) & (y > .36) & (y > .43 - (x - .10) * .13) & (grey < 105)).astype(np.float32), 6)
    low = ndimage.gaussian_filter(grey, 14)
    wide = ndimage.gaussian_filter(grey, 90)
    fine = grey - low
    # The big worn patches are what burns out: they come half way back to the leather around them.
    flat = wide + (low - wide) * .55
    leather = flat * .74 + np.where(fine > 0, fine * 1.35, fine * 1.55)
    cloth = flat * .80 + fine * 1.7
    tone = leather * (1 - sleeve) + cloth * sleeve
    folds = np.clip(surface[..., 1].astype(np.float32) / 255, 0, 1) ** .8
    new = c * (tone / np.maximum(grey, 1))[..., None]
    new = new * .86 + new.mean(2, keepdims=True) * .14  # less yellow
    new *= (.75 + .25 * folds)[..., None]
    calm = (c * .88 + grey[..., None] * .12) * .93  # skin: a little less red under orange light
    out = new * (1 - skin[..., None]) + calm * skin[..., None]
    return np.clip(out, 0, 255).astype(np.uint8), skin, sleeve


def main():
    p = argparse.ArgumentParser(prog="weapon_polish")
    p.add_argument("--out", default=os.path.join(ROOT, ".tmp", "asset-staging", "processed", "weapons-polished"))
    p.add_argument("--only", choices=("arms", "shotgun"))
    args = p.parse_args()
    if args.only != "shotgun":
        color, surface = load("Arms_FP", "BC")[..., :3], load("Arms_FP", "MOS")
        new, skin, sleeve = gloves(color, surface)
        for name, m in (("leather", (skin < .02) & (sleeve < .02)), ("cloth", (skin < .02) & (sleeve > .98)), ("skin", skin > .98)):
            print(name, round(float(m.mean()), 3), "mean before", color[m].mean(0).round(1), "after", new[m].mean(0).round(1), flush=True)
        save(new, args.out, "Arms_FP", "BC")
    if args.only != "arms":
        color, surface, normal = load("Weapon_Shotgun", "BC")[..., :3].copy(), load("Weapon_Shotgun", "MOS"), load("Weapon_Shotgun", "N")[..., :3].copy()
        sights(color, surface, normal)
        walnut(color)
        for a, kind in ((color, "BC"), (surface, "MOS"), (normal, "N")):
            save(a, args.out, "Weapon_Shotgun", kind)


if __name__ == "__main__":
    main()
