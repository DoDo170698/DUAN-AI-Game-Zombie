"""The enamel plate with a name that the trailer lays over a picture, like the street signs of the game and the 6 of its icon.

    python -I tools/film/plate.py <out.png> <name> [line]

Blue enamel with a white line inside its edge, chipped to rust at the corners; above the name a small line, as "Đường" stands above
the name of a street. The same words always chip in the same places.
"""
import sys
import zlib
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

FONTS = Path(__file__).resolve().parents[2] / "Assets/GameZombie/UI/Fonts"
INK, BLUE, DEEP, RUST, DARK = (244, 241, 234), (31, 86, 130), (20, 58, 92), (146, 78, 38), (54, 28, 18)
MORE = 2                                                             # drawn larger and made smaller, for smooth edges


def noise(rng, h, w, cell):
    """Smooth spots of about this size, 0 to 1."""
    small = rng.random((h // cell + 3, w // cell + 3)).astype(np.float32)
    big = Image.fromarray((small * 255).astype(np.uint8)).resize(((w // cell + 3) * cell, (h // cell + 3) * cell), Image.BICUBIC)
    return np.asarray(big, np.float32)[cell:cell + h, cell:cell + w] / 255


def plate(name, line="", size=104, shadow=26):
    """An RGBA picture. size: height of the letters of the name in the film."""
    k, rng = size * MORE / 104, np.random.default_rng(zlib.crc32((name + line).encode()))
    big, small = ImageFont.truetype(str(FONTS / "BarlowCondensed-SemiBold.ttf"), round(104 * k)), ImageFont.truetype(str(FONTS / "BeVietnamPro-Bold.ttf"), round(27 * k))
    probe = ImageDraw.Draw(Image.new("L", (8, 8)))
    nb, lb = probe.textbbox((0, 0), name, big), probe.textbbox((0, 0), line, small) if line else (0, 0, 0, 0)
    # Vietnamese capitals carry their marks high above the line: the room is measured for all of them, so that plates match.
    top = probe.textbbox((0, 0), "ẾỂỘ", big)
    inner, gap = round(34 * k), round(8 * k)
    w = max(nb[2] - nb[0], lb[2] - lb[0]) + 2 * inner + round(20 * k)
    head = (lb[3] + gap) if line else 0
    h = head + (top[3] - top[1]) + 2 * round(24 * k)
    grid = np.mgrid[0:h, 0:w].astype(np.float32)
    fade = (grid[0] / h * .7 + grid[1] / w * .3)[..., None]
    body = np.array(BLUE, np.float32) * (1.12 - .2 * fade) * (1 - fade * .25) + np.array(DEEP, np.float32) * fade * .25
    body *= (.93 + .14 * noise(rng, h, w, round(60 * k)))[..., None]
    face = Image.fromarray(np.clip(body, 0, 255).astype(np.uint8))
    d = ImageDraw.Draw(face)
    edge, line_w, r = round(13 * k), max(2, round(4.5 * k)), round(20 * k)
    d.rounded_rectangle([edge, edge, w - 1 - edge, h - 1 - edge], radius=round(r * .62), outline=INK, width=line_w)
    words = Image.new("L", (w, h), 0)
    for canvas, ink in ((d, INK), (ImageDraw.Draw(words), 255)):
        if line:
            canvas.text(((w - lb[2] - lb[0]) / 2, round(20 * k)), line, font=small, fill=ink)
        canvas.text(((w - nb[2] - nb[0]) / 2, round(24 * k) + head - top[1]), name, font=big, fill=ink)
    art = np.asarray(face, np.float32)
    keep = np.asarray(words.filter(ImageFilter.MaxFilter(2 * round(5 * k) + 1)).filter(ImageFilter.GaussianBlur(4 * k)), np.float32) / 255
    # Chips: nearest to a corner the enamel is gone first.
    corner = np.minimum.reduce([np.hypot(grid[0] - y, grid[1] - x) / (h * .5) + s for (y, x), s in
                                zip(((0, 0), (0, w), (h, 0), (h, w)), rng.uniform(.0, .75, 4))])
    rough = .62 * noise(rng, h, w, round(26 * k)) + .26 * noise(rng, h, w, round(9 * k)) + .12 * noise(rng, h, w, max(2, round(3 * k))) - .8 * keep
    chip = np.clip((rough * .8 + .1 - corner) * 14, 0, 1)
    rim = np.clip((rough * .8 + .17 - corner) * 14, 0, 1) - chip
    metal = np.array(RUST, np.float32) * (.6 + .8 * noise(rng, h, w, round(6 * k)))[..., None]
    metal = metal * (1 - .5 * np.clip((rough * .8 - .12 - corner) * 8, 0, 1))[..., None]
    art = art * (1 - chip[..., None]) + metal * chip[..., None]
    art = art * (1 - rim[..., None] * .7) + np.array(INK, np.float32) * .82 * rim[..., None] * .7
    # A soft shine along the upper edge and a dark lower one make it a thing and not a box.
    art += 26 * np.exp(-((grid[0] - 5 * k) / (5 * k)) ** 2)[..., None]
    art *= .93 * (1 - .35 * np.exp(-((h - grid[0]) / (6 * k)) ** 2))[..., None]
    mask = Image.new("L", (w, h), 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, w - 1, h - 1], radius=r, fill=255)
    pad = shadow * MORE
    out = Image.new("RGBA", (w + 2 * pad, h + 2 * pad), (0, 0, 0, 0))
    dark = Image.new("L", out.size, 0)
    dark.paste(mask, (pad, pad + round(6 * k)))
    out.putalpha(dark.filter(ImageFilter.GaussianBlur(pad * .42)).point(lambda v: int(v * .8)))
    sign = Image.fromarray(np.clip(art, 0, 255).astype(np.uint8)).convert("RGBA")
    sign.putalpha(mask)
    out.alpha_composite(sign, (pad, pad))
    return out.resize((out.width // MORE // 2 * 2, out.height // MORE // 2 * 2), Image.LANCZOS)


if __name__ == "__main__":
    plate(*sys.argv[2:4]).save(sys.argv[1])
