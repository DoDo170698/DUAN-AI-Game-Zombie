"""Clean-up of source pictures for hq_textures.py: brand names and foreign words are removed or replaced by invented Vietnamese ones.

EDITS: material key -> list of steps. Places are fractions of the picture, x0, y0, x1, y1 with row 0 on top.
  ("fill", place)                 smooth fill from the rim, with the grain of the rim
  ("clone", place, (dx, dy))      copies the part that lies dx, dy away, with soft edges
  ("flat", place)                 only the normal map: takes out raised or engraved letters
  ("text", place, words, colour[, turn[, font]])   words fitted into the place
  ("paper", place, drawing[, turn])  a drawing of this module, for labels and pictures in frames
"""
import glob
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFont

import hq_mesh
import hq_pictures

FONTS = os.path.join(hq_mesh.ROOT, "Assets", "GameZombie", "UI", "Fonts")
_size = {}
WHITE, BLACK = (0.86, 0.85, 0.80), (0.10, 0.10, 0.11)


def extinguisher(w, h):
    """Paper label of a powder extinguisher, invented."""
    im = Image.new("RGBA", (w, h), (222, 219, 208, 255))
    d = ImageDraw.Draw(im)
    d.rectangle((w * 0.33, 0, w * 0.70, h * 0.30), fill=(28, 52, 112, 255))
    d.text((w * 0.515, h * 0.15), "BỘT BC 4 KG", font=font("bold", int(h * 0.15)), fill=(235, 235, 230, 255), anchor="mm")
    d.text((w * 0.515, h * 0.42), "BÌNH CHỮA CHÁY", font=font("bold", int(h * 0.13)), fill=(176, 28, 24, 255), anchor="mm")
    for i, t in enumerate(("1. Giật chốt an toàn", "2. Hướng vòi vào gốc lửa", "3. Bóp cò, quét ngang")):
        d.text((w * 0.02, h * (0.16 + 0.2 * i)), t, font=font("regular", int(h * 0.1)), fill=(30, 30, 34, 255), anchor="lm")
    for i, t in enumerate(("Kiểm tra: 03/2024", "Kiểm tra lại: 09/2024", "Đội PCCC phường")):
        d.text((w * 0.72, h * (0.16 + 0.2 * i)), t, font=font("regular", int(h * 0.1)), fill=(30, 30, 34, 255), anchor="lm")
    d.rectangle((0, h * 0.74, w, h), fill=(186, 92, 30, 255))
    d.text((w * 0.5, h * 0.87), "KHÔNG DÙNG CHO THIẾT BỊ ĐIỆN TRÊN 1000 V", font=font("cond", int(h * 0.15)), fill=(240, 236, 224, 255), anchor="mm")
    return np.asarray(im, np.float32) / 255


KRAFT = (0.72, 0.58, 0.41)


def danger(w, h):
    im = Image.new("RGBA", (w, h), (206, 200, 186, 255))
    d = ImageDraw.Draw(im)
    d.rectangle((0, 0, w, h * 0.34), fill=(170, 34, 28, 255))
    d.text((w / 2, h * 0.17), "NGUY HIỂM", font=font("bold", int(min(h * 0.2, w * 0.145))), fill=(236, 230, 214, 255), anchor="mm")
    d.polygon([(w * 0.5, h * 0.38), (w * 0.30, h * 0.70), (w * 0.70, h * 0.70)], fill=(222, 172, 34, 255), outline=(24, 24, 26, 255))
    d.line([(w * 0.53, h * 0.44), (w * 0.465, h * 0.57), (w * 0.535, h * 0.57), (w * 0.47, h * 0.68)], fill=(24, 24, 26, 255), width=max(2, w // 40))
    d.text((w / 2, h * 0.84), "CÓ ĐIỆN", font=font("bold", int(min(h * 0.17, w * 0.15))), fill=(24, 24, 26, 255), anchor="mm")
    return np.asarray(im, np.float32) / 255


def plate(w, h):
    """Number plate of a motorbike; there is no province 00."""
    im = Image.new("RGBA", (w, h), (214, 212, 204, 255))
    d = ImageDraw.Draw(im)
    k = min(w, h)
    d.rounded_rectangle((k * 0.04, k * 0.04, w - k * 0.04, h - k * 0.04), radius=k * 0.08, outline=(30, 30, 32, 255), width=max(2, int(k * 0.03)))
    d.text((w / 2, h * 0.29), "00-B1", font=font("bold", int(min(h * 0.36, w * 0.24))), fill=(26, 26, 30, 255), anchor="mm")
    d.text((w / 2, h * 0.69), "047.21", font=font("bold", int(min(h * 0.38, w * 0.25))), fill=(26, 26, 30, 255), anchor="mm")
    return np.asarray(im, np.float32) / 255


def mirrored(draw):
    """For a place whose picture lies back to front on the model."""
    return lambda w, h: draw(w, h)[:, ::-1]


def cement(small):
    """One printed side of an invented cement brand, reading along the bag."""
    def draw(w, h):
        im = Image.new("RGBA", (w, h), tuple(int(255 * c) for c in KRAFT) + (255,))
        d = ImageDraw.Draw(im)
        ink = (52, 46, 40, 255) if small else (176, 38, 32, 255)
        d.text((w / 2, h * 0.34), "XI MĂNG", font=font("bold", int(min(h * 0.42, w * 0.19))), fill=ink, anchor="mm")
        d.text((w / 2, h * 0.64), "BẾN SƯƠNG", font=font("cond", int(min(h * 0.24, w * 0.14))), fill=ink, anchor="mm")
        d.text((w / 2, h * 0.86), "PCB 40   ·   50 KG   ·   TRÁNH ẨM", font=font("cond", int(min(h * 0.12, w * 0.06))), fill=(52, 46, 40, 255), anchor="mm")
        d.line([(w * 0.06, h * 0.75), (w * 0.94, h * 0.75)], fill=ink, width=max(2, h // 90))
        return np.asarray(im, np.float32) / 255
    return draw


EDITS = {
    "p:korean_fire_extinguisher_01#0": [("fill", (0.025, 0.015, 0.325, 0.118)), ("text", (0.03, 0.03, 0.32, 0.105), "CHỮA CHÁY", WHITE), ("paper", (0.19, 0.585, 0.423, 0.673), extinguisher), ("fill", (0.925, 0.07, 0.97, 0.17))],
    "p:Megaphone_01#0": [("fill", (0.665, 0.912, 0.765, 0.932))],
    "s:stereo-mixer#0": [("fill", (0.375, 0.003, 0.48, 0.038)), ("fill", (0.41, 0.305, 0.585, 0.342)), ("fill", (0.14, 0.64, 0.205, 0.775)), ("fill", (0.762, 0.765, 0.8, 0.822))],
    "s:stage-monitor#0": [("fill", (0.825, 0.03, 0.905, 0.125)), ("fill", (0.825, 0.5, 0.935, 0.602))],
    "s:microphone#0": [("fill", (0.52, 0.675, 0.58, 0.705))],
    "p:power_box_01#0": [("fill", (0.485, 0.505, 0.635, 0.548)), ("fill", (0.08, 0.515, 0.17, 0.602)), ("fill", (0.435, 0.622, 0.488, 0.682))],
    "p:utility_box_01#0": [("paper", (0.362, 0.876, 0.443, 0.963), danger, 180)],
    "p:utility_box_02#0": [("paper", (0.406, 0.677, 0.47, 0.745), danger, 90)],
    "p:security_camera_01#0": [("fill", (0.04, 0.952, 0.15, 0.992))],
    "p:security_camera_02#0": [("fill", (0.415, 0.2, 0.445, 0.24)), ("fill", (0.002, 0.605, 0.03, 0.645)), ("fill", (0.35, 0.605, 0.38, 0.645)), ("fill", (0.87, 0.855, 0.94, 0.955))],
    "p:plastic_jerrycan#0": [("fill", (0.08, 0.512, 0.262, 0.615)), ("fill", (0.425, 0.815, 0.575, 0.93)), ("fill", (0.11, 0.215, 0.37, 0.285))],
    "p:cement_bag#0": [("fill", (0.06, 0.04, 0.38, 0.12)), ("fill", (0.585, 0.035, 0.9, 0.115)), ("text", (0.08, 0.05, 0.36, 0.112), "XI MĂNG", KRAFT, 180), ("text", (0.6, 0.045, 0.885, 0.107), "XI MĂNG", KRAFT, 180),
                       ("paper", (0.068, 0.16, 0.592, 0.50), cement(True), 90), ("paper", (0.06, 0.585, 0.585, 0.95), cement(False), 270), ("paper", (0.66, 0.42, 0.775, 0.94), cement(True), 270), ("paper", (0.785, 0.42, 0.885, 0.93), cement(True), 90)],
    "p:small_lpg_tank#0": [("clone", (0.665, 0.79, 0.835, 0.93), (-0.165, 0)), ("fill", (0.636, 0.698, 0.71, 0.74)), ("fill", (0.674, 0.79, 0.725, 0.85))],
    "p:portable_generator#0": [("fill", (0.375, 0.957, 0.53, 0.999))],
    "p:WetFloorSign_01#0": [("fill", (0.055, 0.565, 0.195, 0.622)), ("fill", (0.05, 0.38, 0.205, 0.42)), ("fill", (0.118, 0.80, 0.17, 0.935)), ("fill", (0.315, 0.79, 0.365, 0.95)),
                            ("text", (0.055, 0.568, 0.195, 0.62), "CHÚ Ý", BLACK, 180), ("text", (0.05, 0.38, 0.205, 0.42), "SÀN ƯỚT", BLACK, 180), ("text", (0.118, 0.80, 0.17, 0.935), "CHÚ Ý", BLACK, 90), ("text", (0.317, 0.79, 0.363, 0.95), "SÀN ƯỚT", BLACK, 90)],
    "p:metal_tool_chest#0": [("fill", (0.255, 0.312, 0.296, 0.428))],
    "p:tire_pump#0": [("fill", (0.55, 0.512, 0.608, 0.94))],
    "p:industrial_pastic_container#0": [("fill", (0.07, 0.475, 0.155, 0.56)), ("fill", (0.74, 0.595, 0.80, 0.645))],
    "p:old_military_crate#0": [("fill", (0.812, 0.785, 0.85, 0.995))],
    "p:old_military_compressor#0": [("fill", (0.105, 0.68, 0.16, 0.98))],
    "p:Television_01#0": [("fill", (0.365, 0.685, 0.47, 0.722)), ("fill", (0.495, 0.72, 0.53, 0.84)), ("fill", (0.828, 0.045, 0.866, 0.122)), ("fill", (0.635, 0.725, 0.782, 0.832))],
    "p:boombox#0": [("fill", (0.54, 0.365, 0.67, 0.505)), ("fill", (0.715, 0.495, 0.835, 0.625)), ("fill", (0.695, 0.755, 0.825, 0.885)), ("fill", (0.01, 0.11, 0.1, 0.14))],
    "p:wall_clock#0": [("fill", (0.24, 0.60, 0.31, 0.65))],
    "p:cassette_player#0": [("fill", (0.365, 0.772, 0.545, 0.802))],
    "p:plastic_thermos#0": [("flat", (0.782, 0.89, 0.912, 0.965)), ("fill", (0.785, 0.90, 0.91, 0.955))],
    "p:BarberShopChair_01#0": [("clone", (0.545, 0.098, 0.665, 0.128), (0, -0.028))],
    "p:plastic_container#0": [("fill", (0.438, 0.81, 0.494, 0.868))],
    "p:hanging_picture_frame_01#1~1": [("paper", (0.165, 0, 0.835, 1), hq_pictures.lotus)],
    "p:hanging_picture_frame_01#1~2": [("paper", (0.165, 0, 0.835, 1), hq_pictures.rules)],
    "p:hanging_picture_frame_02#0~1": [("paper", (0, 0.215, 1, 0.80), hq_pictures.countryside)],
    "p:hanging_picture_frame_02#0~2": [("paper", (0, 0.215, 1, 0.80), hq_pictures.award)],
    "p:wine_bottles_01#3": [("paper", (0, 0, 1, 1), hq_pictures.label("RƯỢU NẾP CẨM", "Ủ MEN LÁ  ·  BẾN SƯƠNG", "750 ml  ·  29 % vol", (214, 196, 158), (92, 20, 44)))],
    "p:wine_bottles_01#6": [("paper", (0, 0, 1, 1), hq_pictures.label("RƯỢU GẠO", "NẤU THỦ CÔNG", "650 ml  ·  35 % vol", (226, 220, 200), (30, 74, 60)))],
    "p:wine_bottles_01#9": [("paper", (0, 0, 1, 1), hq_pictures.label("RƯỢU CHUỐI HỘT", "NGÂM BA NĂM  ·  BẾN SƯƠNG", "700 ml  ·  35 % vol", (222, 208, 170), (120, 62, 20)))],
    "p:wine_bottles_01#11": [("paper", (0, 0, 1, 1), hq_pictures.label("VANG TRÁI CÂY", "DÂU TẰM  ·  BẾN SƯƠNG", "700 ml  ·  12 % vol", (228, 214, 186), (130, 26, 40)))],
    "s:super-cub#0": [("fill", (0.268, 0.095, 0.326, 0.165)), ("fill", (0.348, 0.092, 0.412, 0.155)), ("fill", (0.81, 0.195, 0.866, 0.23)), ("fill", (0.91, 0.368, 0.946, 0.425)), ("fill", (0.578, 0.272, 0.656, 0.338)),
                      ("fill", (0.638, 0.728, 0.702, 0.768)), ("fill", (0.795, 0.655, 0.836, 0.748)), ("fill", (0.778, 0.842, 0.838, 0.912)), ("fill", (0.024, 0.184, 0.068, 0.232))],
    "s:scooter-ds50#0": [("fill", (0.115, 0.512, 0.228, 0.568)), ("fill", (0.218, 0.878, 0.322, 0.922)), ("fill", (0.435, 0.885, 0.538, 0.976)), ("paper", (0.815, 0.622, 0.892, 0.692), mirrored(plate), 270)],
    "s:washing-machine#0": [("fill", (0.04, 0.745, 0.20, 0.80))],
    "s:electric-fan#0": [("fill", (0.18, 0.418, 0.305, 0.455)), ("fill", (0.435, 0.838, 0.565, 0.912)), ("fill", (0.055, 0.585, 0.108, 0.635)), ("fill", (0.055, 0.775, 0.108, 0.825))],
    "s:treadle-sewing-machine#1": [("fill", (0.362, 0.258, 0.465, 0.29)), ("fill", (0.345, 0.30, 0.525, 0.338)), ("fill", (0.175, 0.485, 0.355, 0.525))],
    "p:vintage_suitcase#1": [("clone", (0.515, 0.25, 0.795, 0.595), (0, 0.36)), ("fill", (0.18, 0.12, 0.34, 0.17)), ("fill", (0.03, 0.25, 0.09, 0.40))],
}


def native(path):
    if path not in _size:
        with Image.open(path) as im:
            _size[path] = im.size
    return _size[path]


def alpha(src, m):
    """Poly Haven keeps the outline of leaves in a picture of its own; its glTF does not name it."""
    if not src.startswith("p:") or not m["base"]:
        return None
    stem = os.path.join(os.path.dirname(m["base"]), os.path.basename(m["base"]).split("_diff")[0])
    found = glob.glob(stem + "_alpha*") + glob.glob(stem + "_opacity*")
    return found[0] if found else None


def font(kind, size):
    return ImageFont.truetype(os.path.join(FONTS, {"bold": "BeVietnamPro-Bold.ttf", "regular": "BeVietnamPro-Regular.ttf", "cond": "BarlowCondensed-SemiBold.ttf"}[kind]), size)


def box(place, a):
    h, w = a.shape[:2]
    return int(place[0] * w), int(place[1] * h), int(np.ceil(place[2] * w)), int(np.ceil(place[3] * h))


def feather(h, w, r):
    y, x = np.minimum(np.arange(h), np.arange(h)[::-1]) + 1, np.minimum(np.arange(w), np.arange(w)[::-1]) + 1
    return np.clip(np.minimum(y[:, None], x[None]) / max(r, 1), 0, 1).astype(np.float32)[:, :, None]


def fill(a, place):
    x0, y0, x1, y1 = box(place, a)
    h, w = y1 - y0, x1 - x0
    r = max(2, min(h, w) // 12)
    top, bottom = a[max(0, y0 - r):y0 or 1, x0:x1].mean(0), a[y1:y1 + r, x0:x1].mean(0) if y1 < a.shape[0] else a[max(0, y0 - r):y0 or 1, x0:x1].mean(0)
    left, right = a[y0:y1, max(0, x0 - r):x0 or 1].mean(1), a[y0:y1, x1:x1 + r].mean(1) if x1 < a.shape[1] else a[y0:y1, max(0, x0 - r):x0 or 1].mean(1)
    smooth = lambda q: np.stack([np.convolve(np.pad(q[:, i], 8, mode="edge"), np.ones(17) / 17, "valid") for i in range(q.shape[1])], 1)
    top, bottom, left, right = smooth(top), smooth(bottom), smooth(left), smooth(right)
    t, s = np.linspace(0, 1, h)[:, None, None], np.linspace(0, 1, w)[None, :, None]
    d = np.stack(np.broadcast_arrays(1 / (t + 0.02), 1 / (1.02 - t), 1 / (s + 0.02), 1 / (1.02 - s)), 0)
    d = d / d.sum(0)
    new = d[0] * top[None] + d[1] * bottom[None] + d[2] * left[:, None] + d[3] * right[:, None]
    rim = a[max(0, y0 - r):y0 or 1, x0:x1]
    if rim.size:
        grain = np.random.default_rng(x0 * 7 + y0).normal(0, float((rim - rim.mean((0, 1))).std()) * 0.5, (h, w, 1))
        new = new + grain
    m = feather(h, w, max(2, r // 2))
    a[y0:y1, x0:x1] = a[y0:y1, x0:x1] * (1 - m) + new.astype(np.float32) * m


def clone(a, place, by):
    x0, y0, x1, y1 = box(place, a)
    h, w = a.shape[:2]
    dx, dy = int(by[0] * w), int(by[1] * h)
    part = a[np.arange(y0 + dy, y1 + dy) % h][:, np.arange(x0 + dx, x1 + dx) % w].copy()
    m = feather(y1 - y0, x1 - x0, max(2, min(y1 - y0, x1 - x0) // 10))
    a[y0:y1, x0:x1] = a[y0:y1, x0:x1] * (1 - m) + part * m


def words(size, text, colour, kind="bold", back=None):
    """Text fitted into size (w, h) as RGBA 0..1."""
    w, h = size
    im = Image.new("RGBA", (w * 2, h * 2), (0, 0, 0, 0) if back is None else tuple(int(255 * c) for c in back) + (255,))
    d, rows = ImageDraw.Draw(im), text.split("\n")
    px = int(h * 2 / len(rows) * 0.86)
    while px > 6 and max(d.textlength(r, font=font(kind, px)) for r in rows) > w * 2 * 0.95:
        px -= 1
    f = font(kind, px)
    step = h * 2 / len(rows)
    for i, r in enumerate(rows):
        d.text((w, step * (i + 0.5)), r, font=f, fill=tuple(int(255 * c) for c in colour) + (255,), anchor="mm")
    return np.asarray(im.resize((w, h), Image.LANCZOS), np.float32) / 255


def put(a, place, rgba, turn=0):
    x0, y0, x1, y1 = box(place, a)
    if turn:
        rgba = np.rot90(rgba, turn // 90)                      # against the clock
    if rgba.shape[:2] != (y1 - y0, x1 - x0):
        rgba = np.asarray(Image.fromarray((np.clip(rgba, 0, 1) * 255).astype(np.uint8)).resize((x1 - x0, y1 - y0), Image.LANCZOS), np.float32) / 255
    m = rgba[:, :, 3:]
    a[y0:y1, x0:x1, :3] = a[y0:y1, x0:x1, :3] * (1 - m) + rgba[:, :, :3] * m


def steps(key):
    return EDITS.get(key, [])


def colour(key, m, a):
    a = a.copy()
    for s in steps(key):
        if s[0] == "fill":
            fill(a, s[1])
        elif s[0] == "clone":
            clone(a, s[1], s[2])
        elif s[0] == "text":
            x0, y0, x1, y1 = box(s[1], a)
            turn = s[4] if len(s) > 4 else 0
            size = (x1 - x0, y1 - y0) if turn % 180 == 0 else (y1 - y0, x1 - x0)
            put(a, s[1], words(size, s[2], s[3], s[5] if len(s) > 5 else "bold"), turn)
        elif s[0] == "paper":
            x0, y0, x1, y1 = box(s[1], a)
            turn = s[3] if len(s) > 3 else 0
            put(a, s[1], s[2](*((x1 - x0) * 2, (y1 - y0) * 2)[::1 if turn % 180 == 0 else -1]), turn)
    return a


def normal(key, m, a):
    a = a.copy()
    for s in steps(key):
        if s[0] in ("fill", "flat", "paper"):
            x0, y0, x1, y1 = box(s[1], a)
            t = feather(y1 - y0, x1 - x0, 6)
            a[y0:y1, x0:x1] = a[y0:y1, x0:x1] * (1 - t) + np.array([0.5, 0.5, 1], np.float32) * t
        elif s[0] == "clone":
            clone(a, s[1], s[2])
    return a


def mask(key, m, a):
    a = a.copy()
    for s in steps(key):
        if s[0] == "fill":
            fill(a, s[1])
        elif s[0] == "clone":
            clone(a, s[1], s[2])
        elif s[0] == "paper":
            x0, y0, x1, y1 = box(s[1], a)
            a[y0:y1, x0:x1] = (1, 0.75, 0)
    return a
