"""Atlas of the fairground light rings: twelve cells of the shared swatch atlas and painted boards, so a ring needs one material.

    python -I tools/blender/boss_textures.py <output folder>
"""
import ast, json, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
SURFACES = os.path.join(ROOT, "Assets", "GameZombie", "Art", "Textures", "Surfaces")
FONT = os.path.join(ROOT, "Assets", "GameZombie", "UI", "Fonts", "BeVietnamPro-Bold.ttf")
S, C = 1024, 256
CELLS = ["paint_red", "paint_yellow", "paint_grey", "metal_iron", "metal_black", "plywood", "rubber", "concrete", "ceramic_white", "metal_brass", "cloth_red", "cloth_yellow"]
RECTS = {"board": (0, 768, 512, 256), "fair": (512, 768, 384, 128), "on": (512, 896, 128, 128), "off": (640, 896, 128, 128), "stripe": (768, 896, 256, 128), "bolt": (896, 768, 128, 128)}
CREAM, INK, RED, YELLOW = (205, 194, 160), (34, 30, 28), (142, 32, 26), (196, 146, 44)


def main(out):
    names = []
    for node in ast.parse(open(os.path.join(os.path.dirname(__file__), "env_textures.py"), encoding="utf-8").read()).body:
        if isinstance(node, ast.Assign) and getattr(node.targets[0], "id", "") == "SWATCHES":
            names = [t[0] for t in ast.literal_eval(node.value)]
    maps = {}
    for kind in ("BC", "N", "MOS"):
        source = Image.open(os.path.join(SURFACES, "T_Env_Swatch_%s.png" % kind))
        im = Image.new(source.mode, (S, S), (128, 128, 255) if kind == "N" else (0, 255, 0, 80) if kind == "MOS" else CREAM)
        for i, name in enumerate(CELLS):
            r, c = divmod(names.index(name), 8)
            im.paste(source.crop((c * C, r * C, (c + 1) * C, (r + 1) * C)), (i % 4 * C, i // 4 * C))
        maps[kind] = im

    im = maps["BC"].convert("RGB"); d = ImageDraw.Draw(im)
    f = lambda size: ImageFont.truetype(FONT, size)

    def board(rect, colour, lines, ink):
        x, y, w, h = RECTS[rect]
        d.rectangle((x, y, x + w - 1, y + h - 1), fill=colour)
        for text, size, cy in lines:
            d.text((x + w / 2, y + h * cy), text, font=f(size), fill=ink, anchor="mm")

    board("board", YELLOW, [("CẦU DAO", 92, 0.33), ("GIÀN ĐÈN HỘI CHỢ", 45, 0.74)], INK)
    x, y, w, h = RECTS["board"]; d.rectangle((x + 10, y + 10, x + w - 11, y + h - 11), outline=INK, width=5)
    board("fair", RED, [("HỘI CHỢ XUÂN", 43, 0.5)], CREAM)
    board("on", (38, 92, 58), [("BẬT", 50, 0.5)], CREAM)
    x, y, w, h = RECTS["stripe"]; d.rectangle((x, y, x + w, y + h), fill=YELLOW)
    for i in range(-2, 6):
        d.polygon([(x + i * 64, y + h), (x + i * 64 + 32, y + h), (x + i * 64 + 32 + h, y), (x + i * 64 + h, y)], fill=INK)
    board("off", RED, [("TẮT", 50, 0.5)], CREAM)
    x, y, w, h = RECTS["bolt"]; d.rectangle((x, y, x + w, y + h), fill=YELLOW)
    d.polygon([(x + 64, y + 12), (x + 116, y + 108), (x + 12, y + 108)], outline=INK, width=6)
    d.polygon([(x + 70, y + 40), (x + 50, y + 74), (x + 63, y + 74), (x + 56, y + 100), (x + 80, y + 64), (x + 66, y + 64)], fill=INK)

    # Weather only on the painted boards; the cells already have theirs.
    rng = np.random.default_rng(19)
    noise = lambda n: np.asarray(Image.fromarray((rng.random((n, 4 * n)) * 255).astype(np.uint8)).resize((S, 256), Image.BICUBIC), np.float32) / 255
    a = np.asarray(im, np.float32) / 255
    big, mid, fine = noise(5), noise(24), noise(90)
    chips = np.clip((0.5 * big + 0.3 * mid + 0.4 * fine - 0.88) / 0.05, 0, 1)[..., None]
    dirt = np.clip(0.6 * big + 0.4 * mid - 0.5, 0, 1)[..., None]
    part = a[768:] * (0.88 + 0.18 * fine[..., None]) * (1 - 0.6 * dirt)
    a = a.copy(); a[768:] = part * (1 - chips) + np.array((0.22, 0.14, 0.1)) * chips
    maps["BC"] = Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8))
    os.makedirs(out, exist_ok=True)
    for kind, im in maps.items():
        im.save(os.path.join(out, "T_Env_BossRing_%s.png" % kind))
    json.dump({"size": S, "cells": CELLS, "rects": RECTS}, open(os.path.join(out, "rects.json"), "w"))


main(sys.argv[1])
