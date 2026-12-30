"""Contact sheet of one page of the HQ props, drawn from the finished meshes and atlas (no Blender): level 0 large, level 2 beside it."""
import json
import os

import numpy as np
from PIL import Image

import _splat as S
from hq_mesh import WORK


def page(name, out, size=250, columns=6, yaw=-28, only=None, path=None, pitch=18):
    info = json.load(open(os.path.join(WORK, "pages", name + ".json"), encoding="utf-8"))
    d = np.load(os.path.join(WORK, "pages", name + ".npz"))
    base = os.path.join(out, "Assets/GameZombie/Art/Textures/HQ/T_Env_" + name)
    bc = S.picture(base + ("_BC.png" if os.path.exists(base + "_BC.png") else "_BC.jpg"), int(os.environ.get("GZ_SHEET_PX", 2048)))
    leaf = os.path.exists(base + "_BC.png")
    flat = {"GlassClear": (0.8, 0.9, 0.9, 0), "GlowWarm": (1, 0.85, 0.6, 1)}
    cells = []
    for p in info["pieces"]:
        if p["of"] or only and not any(o in p["name"] for o in only):
            continue
        pics = []
        for level in dict.fromkeys((0, len(p["triangles"]) - 1)):
            k = f"{p['name']}/{level}/"
            s = d[k + "s"]

            def shade(uv, t, s=s):
                c = S.look(bc, uv).copy()
                if not leaf:
                    c[:, 3] = 1
                for i, slot in enumerate(p["slots"]):
                    if slot in flat:
                        c[s[t] == i] = flat[slot]
                return c
            part = dict(v=d[k + "v"].astype(float), f=d[k + "f"], n=d[k + "n"].astype(float), uv=d[k + "uv"], shade=shade, both=leaf)
            pics.append(S.render([part], size if not level else size // 2, yaw, pitch, density=2.6 if not level else 3.5)[0])
        im = Image.new("RGB", (size + size // 2, size), (60, 64, 72))
        im.paste(pics[0], (0, 0))
        if len(pics) > 1:
            im.paste(pics[1], (size, size // 2))
        q = np.array(p["max"]) - p["min"]
        cells.append((im, [p["name"][3:], "%.2f x %.2f x %.2f m" % tuple(q), "/".join(map(str, p["triangles"]))]))
    path = path or os.path.join(WORK, "sheets", name + ".jpg")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    wide(cells, columns, size + size // 2, size, path, f"{name}  mật độ x{info['density']}  đầy {info['fill']:.0%}")
    print(path)


def wide(cells, columns, w, h, path, title):
    from PIL import ImageDraw, ImageFont
    font = ImageFont.truetype("C:/Windows/Fonts/arial.ttf", 12)
    H = h + 46
    rows = (len(cells) + columns - 1) // columns
    im = Image.new("RGB", (min(columns, len(cells)) * w, rows * H + 18), (28, 29, 32))
    d = ImageDraw.Draw(im)
    d.text((4, 2), title, font=font, fill=(255, 255, 255))
    for k, (pic, text) in enumerate(cells):
        x, y = k % columns * w, k // columns * H + 18
        im.paste(pic, (x, y))
        for i, t in enumerate(text):
            d.text((x + 3, y + h + 1 + 14 * i), t, font=font, fill=(255, 226, 150) if i == 0 else (180, 190, 200))
    im.save(path, quality=90)
