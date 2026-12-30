"""Draws the scenes that survivor_look.py wrote down (out.npz), one below the other, with numpy only: no Blender, no graphics card.

    python -X utf8 -I tools/art/survivor_quick.py out.jpg before.npz after.npz [--label "0.6.2,0.7"] [--light street|studio] [--ss 1] [--small 1024] [--clay]
"""
import argparse
import os
import sys
import time

import cv2
import numpy as np

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _look as lk  # noqa: E402

cv2.setNumThreads(2)


def main():
    a = argparse.ArgumentParser()
    a.add_argument("out")
    a.add_argument("scenes", nargs="+")
    a.add_argument("--label", default="")
    a.add_argument("--light", default="street")
    a.add_argument("--ss", type=int, default=1)
    a.add_argument("--small", type=int, default=None, help="largest texture; default: 1024 without supersampling")
    a.add_argument("--exposure", type=float, default=1.0)
    a.add_argument("--clay", action="store_true")
    a = a.parse_args()
    t0, rows, cache = time.time(), [], {}
    for path in a.scenes:
        d = np.load(path)
        parts = []
        for k in range(int(d["parts"])):
            stem = str(d[f"stem{k}"])
            m = dict(co=d[f"co{k}"].astype(float), tri=d[f"tri{k}"], uv=d[f"uv{k}"].astype(float), no=d[f"no{k}"].astype(float))
            if os.path.exists(stem + "_BC.png"):
                if stem not in cache:
                    cache[stem] = lk.load(stem, a.small or (1024 if a.ss == 1 else None))
                m |= cache[stem]
            else:
                m["flat"] = ((.10, .10, .10), .5)
            parts.append(m)
        size = tuple(int(v) for v in d["size"])
        im = lk.render(parts, size, d["eye"], d["aim"], float(d["tall"]), light=a.light, ss=a.ss, shadow=1800 if a.ss == 1 else 2600, clay=a.clay, exposure=a.exposure)
        rows.append(im.astype(np.float32))
        print("ROW", os.path.basename(path), len(parts), "parts", round(time.time() - t0, 1), "s", flush=True)
    im = np.vstack(rows)
    if a.label:
        from PIL import Image, ImageDraw, ImageFont
        q = Image.fromarray(np.clip(im * 255 + .5, 0, 255).astype(np.uint8))
        pen, font = ImageDraw.Draw(q), ImageFont.truetype("arial.ttf", 30)
        y = 0
        for r, text in zip(rows, a.label.split(",")):
            pen.text((18, y + 12), text, font=font, fill=(255, 226, 160), stroke_width=2, stroke_fill=(0, 0, 0))
            y += r.shape[0]
        im = np.asarray(q).astype(np.float32) / 255
    lk.save(a.out, im)
    print("QUICK", a.out, im.shape[1], "x", im.shape[0], round(time.time() - t0, 1), "s")


if __name__ == "__main__":
    main()
