"""Paint of the relief locker: one small atlas, drawn from nothing but text and noise (Be Vietnam Pro, OFL).

    python -I tools/blender/rogue_textures.py <output folder>
"""
import json, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
S = 1024
RECTS = {"band_l": (0, 0, 512, 256), "band_r": (512, 0, 512, 256), "head": (0, 256, 1024, 192), "note": (0, 690, 256, 320), "no_1": (256, 448, 192, 128),
         "no_2": (448, 448, 192, 128), "stripe": (256, 576, 768, 96)}
CREAM, INK, GREEN, RED = (196, 187, 160), (30, 52, 44), (47, 97, 82), (128, 38, 30)


def find_font(name):
    for folder, _, files in os.walk(os.path.join(ROOT, ".tmp", "asset-staging", "downloads", "googlefonts")):
        if name in files:
            return os.path.join(folder, name)
    raise SystemExit("missing font " + name)


def noise(rng, cells):
    small = Image.fromarray((rng.random((cells, cells)) * 255).astype(np.uint8))
    return np.asarray(small.resize((S, S), Image.BICUBIC), np.float32) / 255


def main(out):
    bold, regular = find_font("BeVietnamPro-Bold.ttf"), find_font("BeVietnamPro-Regular.ttf")
    im = Image.new("RGB", (S, S), GREEN)
    d = ImageDraw.Draw(im)

    def fill(rect, colour):
        x, y, w, h = RECTS[rect]
        d.rectangle((x, y, x + w - 1, y + h - 1), fill=colour)

    def write(rect, text, colour, part=(0.06, 0.1, 0.94, 0.9), font=bold):
        x, y, w, h = RECTS[rect]
        box = (x + w * part[0], y + h * part[1], x + w * part[2], y + h * part[3])
        size = 400
        while size > 6:
            f = ImageFont.truetype(font, size)
            a = d.multiline_textbbox((0, 0), text, font=f, align="center", spacing=size * 0.12)
            if a[2] - a[0] <= box[2] - box[0] and a[3] - a[1] <= box[3] - box[1]:
                break
            size -= 2
        d.multiline_text(((box[0] + box[2] - a[0] - a[2]) / 2, (box[1] + box[3] - a[1] - a[3]) / 2), text, font=f, fill=colour, align="center", spacing=size * 0.12)

    fill("band_l", CREAM); write("band_l", "TỦ ĐỒ", INK, (0.13, 0.1, 0.87, 0.9))
    fill("band_r", CREAM); write("band_r", "CỨU TRỢ", INK)
    fill("head", INK); write("head", "KHU PHỐ 7", CREAM, (0.05, 0.16, 0.95, 0.84))
    for k in (1, 2):
        fill("no_%d" % k, CREAM); write("no_%d" % k, "0%d" % k, INK)
    x, y, w, h = RECTS["stripe"]
    fill("stripe", CREAM)
    for i in range(-2, 20):
        d.polygon([(x + i * 96, y + h), (x + i * 96 + 48, y + h), (x + i * 96 + 48 + h, y), (x + i * 96 + h, y)], fill=GREEN)

    fill("note", (188, 180, 158)); write("note", "LẤY ĐỦ DÙNG\nNHƯỜNG NGƯỜI\nBỊ THƯƠNG", RED, (0.08, 0.06, 0.92, 0.44))
    write("note", "Đóng tủ sau khi lấy.\nThiếu gì ghi vào sổ.\nTrực đêm: tổ 3, tổ 5", INK, (0.08, 0.52, 0.92, 0.88), regular)

    rng = np.random.default_rng(71)
    c = np.asarray(im, np.float32) / 255
    big, mid, fine = noise(rng, 7), noise(rng, 40), noise(rng, 260)
    chips = np.clip((0.55 * big + 0.3 * mid + 0.4 * fine - 0.93) / 0.05, 0, 1)
    streak = np.asarray(Image.fromarray((rng.random((10, 240)) * 255).astype(np.uint8)).resize((S, S), Image.BICUBIC), np.float32) / 255
    dirt = np.clip(0.45 * big + 0.35 * streak + 0.3 * mid - 0.42, 0, 1)
    c = c * (0.9 + 0.16 * fine[..., None])
    c = c * (1 - 0.75 * dirt[..., None]) + np.array((0.17, 0.14, 0.11)) * 0.75 * dirt[..., None]
    c = c * (1 - chips[..., None]) + np.array((0.24, 0.15, 0.1)) * chips[..., None]
    smooth = np.clip(0.42 - 0.2 * dirt - 0.2 * chips + 0.08 * mid, 0.05, 0.9)
    height = np.asarray(Image.fromarray(((1 - chips) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1)), np.float32) / 255 + 0.05 * fine
    gy, gx = np.gradient(height)
    n = np.dstack((-gx * 1.5, gy * 1.5, np.ones_like(gx)))
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    os.makedirs(out, exist_ok=True)
    save = lambda a, k: Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)).save(os.path.join(out, "T_Env_RogueLocker_%s.png" % k))
    save(c, "BC"); save(n * 0.5 + 0.5, "N")
    save(np.dstack((np.zeros_like(smooth), np.ones_like(smooth), np.zeros_like(smooth), smooth)), "MOS")
    json.dump({"size": S, "rects": RECTS}, open(os.path.join(out, "rects.json"), "w"))


main(sys.argv[1])
