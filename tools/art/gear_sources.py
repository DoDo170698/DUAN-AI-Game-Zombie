"""Textures of the downloaded bags and tools, made ready for the survivors' gear: 2048 px, brand names and red crosses gone.

    python -X utf8 -I tools/art/gear_sources.py [slug ...]

In:  .tmp/asset-staging/downloads/sketchfab/<slug>/gltf/textures (read only)
Out: .tmp/asset-work/gear/tex/<slug>/<material>_{bc,mr,n}.png  (mr as in glTF: G roughness, B metallic)
"""
import os
import sys

import cv2
import numpy as np

ROOT = os.environ.get("GZ_ROOT") or os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SOURCE = os.path.join(ROOT, ".tmp", "asset-staging", "downloads", "sketchfab")
OUT = os.path.join(ROOT, ".tmp", "asset-work", "gear", "tex")
SIZE = 2048

# slug: material -> files without the ending
USED = {
    "backpack-black": ["BackPack", "Zips_and_Buckles"],
    "backpack-school": ["Backpack.002"],
    "messenger-bag": ["156_inch_messenger"],
    "first-aid-pouch": ["medbag", "scizors"],
    "walkie-talkie": ["Chacker"],
    "headlamp": ["Material_black_fabric", "Material_black_plastic", "Material_black_rubber", "Material_glass", "Material_grey_plastic"],
    "canteen": ["Material.002"],
}
# Text and signs of real makers: (slug, material, kind, box as parts of the picture, what counts as ink).
# "all": the whole box is painted over from its rim; a function: only the pixels it picks.
BRANDS = [
    ("walkie-talkie", "Chacker", "bc", (.540, .808, .650, .835), "bright"),
    ("walkie-talkie", "Chacker", "bc", (.540, .900, .670, .940), "bright"),
    ("walkie-talkie", "Chacker", "bc", (.590, .866, .635, .892), "dark"),
    ("walkie-talkie", "Chacker", "n", (.764, .060, .800, .200), "all"),
    ("walkie-talkie", "Chacker", "n", (.893, .810, .928, .920), "all"),
    ("headlamp", "Material_black_fabric", "bc", (0, .30, .065, .62), "yellow"),
    ("headlamp", "Material_black_fabric", "bc", (.66, .24, .73, .55), "yellow"),
    ("headlamp", "Material_black_plastic", "bc", (.40, .52, .55, .75), "bright"),
    ("backpack-school", "Backpack.002", "bc", (.755, .585, .92, .660), "orange"),
]


def read(slug, material, kind):
    name = {"bc": "baseColor", "mr": "metallicRoughness", "n": "normal"}[kind]
    for end in (".png", ".jpeg", ".jpg"):
        p = os.path.join(SOURCE, slug, "gltf", "textures", f"{material}_{name}{end}")
        if os.path.exists(p):
            im = cv2.imdecode(np.fromfile(p, np.uint8), cv2.IMREAD_UNCHANGED)
            if im.dtype == np.uint16:
                im = (im / 257).round().astype(np.uint8)
            if im.ndim == 2:
                im = np.repeat(im[..., None], 3, 2)
            im = im[..., :3]
            return im if im.shape[0] <= 64 else cv2.resize(im, (SIZE, SIZE), interpolation=cv2.INTER_AREA)
    return None


def clean(im, box, ink):
    h, w = im.shape[:2]
    x0, y0, x1, y1 = int(box[0] * w), int(box[1] * h), int(box[2] * w), int(box[3] * h)
    pad = 24
    a, b, c, d = max(0, y0 - pad), min(h, y1 + pad), max(0, x0 - pad), min(w, x1 + pad)
    part = im[a:b, c:d].copy()
    mask = np.zeros(part.shape[:2], np.uint8)
    inner = part[y0 - a:y1 - a, x0 - c:x1 - c].astype(int)
    grey, blue, red = inner.mean(2), inner[..., 0], inner[..., 2]
    pick = {"all": np.ones(grey.shape, bool), "bright": grey > np.median(grey) + 14, "dark": grey < np.median(grey) - 22,
            "yellow": red - blue > 12, "orange": (red - blue > 10) | (grey > 40)}[ink]
    mask[y0 - a:y1 - a, x0 - c:x1 - c] = pick * 255
    mask = cv2.dilate(mask, np.ones((9, 9), np.uint8))
    im[a:b, c:d] = cv2.inpaint(part, mask, 5, cv2.INPAINT_TELEA)


def main():
    want = sys.argv[1:] or list(USED)
    for slug in want:
        folder = os.path.join(OUT, slug)
        os.makedirs(folder, exist_ok=True)
        for material in USED[slug]:
            for kind in ("bc", "mr", "n"):
                im = read(slug, material, kind)
                if im is None:
                    continue
                for s, m, k, box, ink in BRANDS:
                    if (s, m, k) == (slug, material, kind):
                        clean(im, box, ink)
                p = os.path.join(folder, f"{material}_{kind}.png")
                cv2.imencode(".png", im)[1].tofile(p)
                print("TEX", slug, material, kind, im.shape)


if __name__ == "__main__":
    main()
