"""Atlas of the grocery (Tiệm Tạp Hóa, room K01). Every brand, picture and price is made up and drawn here; fonts are
Be Vietnam Pro and Barlow Condensed (OFL, TPA-117 and TPA-118).

    python -I tools/blender/stage_textures.py <output folder> [folder for the plain drawn labels]
A file <output folder>/labels/<name>.png replaces the drawn label of that name (any size, same proportions).
Writes T_Env_K01_{BC,N,MOS}.png and rects.json (pixels at 2048, origin top left).
"""
import json, math, os, sys
import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

sys.stdout.reconfigure(encoding="utf-8")
ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
FONTS = os.path.join(ROOT, ".tmp", "asset-staging", "downloads", "googlefonts")
FILES = {"bold": "bevietnampro/BeVietnamPro-Bold.ttf", "cond": "barlowcondensed/BarlowCondensed-SemiBold.ttf", "regular": "bevietnampro/BeVietnamPro-Regular.ttf"}
S, Q = 2048, 2          # atlas size, supersampling
GROW = 1.18             # one factor on every size below; the rest of the sheet is kept for the next stages
ITEMS = []              # (name, w, h, paint, kind)


def rgb(h):
    return tuple(int(h[i:i + 2], 16) for i in (1, 3, 5))


def mix(a, b, t):
    return tuple(int(x + (y - x) * t) for x, y in zip(a, b))


class Card:
    """One label. Coordinates 0..1 of the label, y down; k is one pixel of the finished atlas."""

    def __init__(self, w, h, base):
        self.w, self.h = w * Q, h * Q
        self.im = Image.new("RGB", (self.w, self.h), rgb(base))
        self.d = ImageDraw.Draw(self.im)
        self.k = Q

    def px(self, *p):
        return [(x * self.w, y * self.h) for x, y in p]

    def fade(self, a, b, y0=0.0, y1=1.0):
        a, b = rgb(a), rgb(b)
        for y in range(int(y0 * self.h), int(y1 * self.h)):
            self.d.line((0, y, self.w, y), fill=mix(a, b, (y / self.h - y0) / (y1 - y0)))

    def rect(self, x0, y0, x1, y1, c, r=0, line=None, lw=0):
        self.d.rounded_rectangle((x0 * self.w, y0 * self.h, x1 * self.w, y1 * self.h), r * self.h, fill=rgb(c) if c else None, outline=rgb(line) if line else None, width=int(lw * Q))

    def oval(self, x, y, rx, ry, c, line=None, lw=0):
        """rx, ry are both in label heights, so rx = ry is a circle."""
        x, y = x * self.w, y * self.h
        self.d.ellipse((x - rx * self.h, y - ry * self.h, x + rx * self.h, y + ry * self.h), fill=rgb(c) if c else None, outline=rgb(line) if line else None, width=int(lw * Q))

    def poly(self, pts, c):
        self.d.polygon(self.px(*pts), fill=rgb(c))

    def shape(self, x, y, s, pts, c):
        self.d.polygon([(x * self.w + a * s * self.h, y * self.h + b * s * self.h) for a, b in pts], fill=rgb(c))

    def line(self, pts, c, w):
        self.d.line(self.px(*pts), fill=rgb(c), width=max(1, int(w * Q)), joint="curve")

    def text(self, s, x0, y0, x1, y1, c, font="bold", edge=None, ew=0, tilt=0, align="center"):
        W, H = (x1 - x0) * self.w, (y1 - y0) * self.h
        size = int(H * 1.5)
        probe = ImageDraw.Draw(Image.new("L", (4, 4)))
        while size > 5:
            f = ImageFont.truetype(os.path.join(FONTS, FILES[font]), size)
            b = probe.multiline_textbbox((0, 0), s, font=f, stroke_width=ew * Q, align=align, spacing=size * 0.1)
            if b[2] - b[0] <= W and b[3] - b[1] <= H:
                break
            size -= 1
        lay = Image.new("RGBA", (int(W) + 8, int(H) + 8), rgb(edge or c) + (0,))
        x = {"center": (lay.width - b[2] - b[0]) / 2, "left": 4 - b[0]}[align]
        ImageDraw.Draw(lay).multiline_text((x, (lay.height - b[3] - b[1]) / 2), s, font=f, fill=rgb(c) + (255,), stroke_width=ew * Q, stroke_fill=rgb(edge) + (255,) if edge else None, align=align, spacing=size * 0.1)
        if tilt:
            lay = lay.rotate(tilt, Image.BICUBIC, expand=True)
        cx, cy = (x0 + x1) / 2 * self.w, (y0 + y1) / 2 * self.h
        self.im.paste(lay, (int(cx - lay.width / 2), int(cy - lay.height / 2)), lay)
        self.d = ImageDraw.Draw(self.im)

    def small(self, x0, y0, x1, n, c, step=0.045):
        """Lines of print too small to read."""
        rng = np.random.default_rng(int(x0 * 999 + y0 * 77 + n))
        for i in range(n):
            y = y0 + i * step
            self.line([(x0, y), (x0 + (x1 - x0) * (0.6 + 0.4 * rng.random()), y)], c, 1.4)

    def hand(self, seed, amount):
        """Bends straight print into marker writing."""
        a = np.asarray(self.im)
        h, w = a.shape[:2]
        rng = np.random.default_rng(seed)
        f = [cv2.resize(rng.random((max(3, h // 34), max(3, w // 34))).astype(np.float32), (w, h), interpolation=cv2.INTER_CUBIC) - 0.5 for _ in range(2)]
        y, x = np.mgrid[0:h, 0:w].astype(np.float32)
        self.im = Image.fromarray(cv2.remap(a, x + f[0] * amount * Q, y + f[1] * amount * Q, cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE))
        self.d = ImageDraw.Draw(self.im)


# --- pictures (x, y centre; s size in label heights) ---------------------------------------------

def bowl(c, x, y, s, rim="#e9e2cf", body="#b5281f"):
    c.oval(x, y, 0.5 * s, 0.17 * s, rim)
    c.oval(x, y + 0.01 * s, 0.45 * s, 0.135 * s, "#c8741f")
    for i in range(7):
        a = i * 0.9
        c.d.arc((x * c.w - (0.4 - i * 0.03) * s * c.h, (y - 0.12 * s) * c.h, x * c.w + (0.36 - i * 0.04) * s * c.h, (y + 0.1 * s) * c.h), 20 + 40 * a, 150 + 40 * a, fill=rgb("#efc65a"), width=int(2.2 * Q))
    c.oval(x - 0.13 * s * c.h / c.w, y - 0.03 * s, 0.1 * s, 0.075 * s, "#f3ecd8"); c.oval(x - 0.13 * s * c.h / c.w, y - 0.03 * s, 0.05 * s, 0.04 * s, "#e58a1c")
    c.oval(x + 0.17 * s * c.h / c.w, y - 0.02 * s, 0.09 * s, 0.04 * s, "#3f8a35")
    c.shape(x, y, s, [(-0.5, 0.02)] + [(-0.5 * math.cos(t), 0.02 + 0.42 * math.sin(t)) for t in np.linspace(0.25, math.pi - 0.25, 12)] + [(0.5, 0.02)] + [(0.5 * math.cos(t), 0.02 + 0.16 * math.sin(t)) for t in np.linspace(0, math.pi, 12)], body)
    for k in (-0.12, 0.0, 0.12):
        c.line([(x + (k + 0.03 * math.sin(t * 7)) * s * c.h / c.w, y - (0.2 + t * 0.22) * s) for t in np.linspace(0, 1, 9)], "#f7efdc", 1.8)


def fish(c, x, y, s, col="#e8e2cc", flip=1):
    c.shape(x, y, s, [(flip * a, b) for a, b in [(-0.5, 0), (-0.3, -0.13), (0, -0.18), (0.25, -0.08), (0.5, -0.2), (0.43, 0), (0.5, 0.2), (0.25, 0.08), (0, 0.17), (-0.3, 0.12)]], col)
    c.oval(x - flip * 0.36 * s * c.h / c.w, y - 0.03 * s, 0.025 * s, 0.025 * s, "#1c2a35")


def leaf(c, x, y, s, a, col):
    r = [(t, 0.2 * math.sin(math.pi * t)) for t in np.linspace(0, 1, 9)]
    p = r + [(t, -b) for t, b in r[::-1]]
    c.shape(x, y, s, [(u * math.cos(a) - v * math.sin(a), u * math.sin(a) + v * math.cos(a)) for u, v in p], col)


def flower(c, x, y, s, petal, heart, n=12):
    for i in range(n):
        leaf(c, x, y, 0.5 * s, i * 2 * math.pi / n, petal)
    c.oval(x, y, 0.18 * s, 0.18 * s, heart)


def bubbles(c, seed, n, col, box=(0, 0, 1, 1)):
    rng = np.random.default_rng(seed)
    for _ in range(n):
        r = 0.02 + 0.06 * rng.random()
        c.oval(box[0] + rng.random() * (box[2] - box[0]), box[1] + rng.random() * (box[3] - box[1]), r, r, None, col, 2)


def calf(c, x, y, s):
    for f in (-1, 1):
        leaf(c, x + f * 0.2 * s * c.h / c.w, y - 0.18 * s, 0.3 * s, -0.35 if f > 0 else math.pi + 0.35, "#6b3a20")
    c.oval(x, y, 0.26 * s, 0.34 * s, "#7c4626"); c.oval(x, y - 0.12 * s, 0.09 * s, 0.17 * s, "#efe6d2")
    c.oval(x, y + 0.22 * s, 0.2 * s, 0.14 * s, "#e7c4ac")
    for f in (-1, 1):
        c.oval(x + f * 0.13 * s * c.h / c.w, y - 0.05 * s, 0.035 * s, 0.045 * s, "#1d1410"); c.oval(x + f * 0.07 * s * c.h / c.w, y + 0.22 * s, 0.022 * s, 0.03 * s, "#5e3527")


def rays(c, x, y, col, n=16):
    for i in range(n):
        a, b = 2 * math.pi * i / n, 2 * math.pi * (i + 0.5) / n
        c.shape(x, y, 3, [(0, 0), (math.cos(a), math.sin(a)), (math.cos(b), math.sin(b))], col)


def crimp(c, col, h=0.06):
    """The welded ends of a plastic bag."""
    for y in (0, 1 - h):
        c.rect(0, y, 1, y + h, col)
        for i in range(0, c.w, 5 * Q):
            c.d.line((i, y * c.h, i, (y + h) * c.h), fill=mix(rgb(col), (0, 0, 0), 0.18), width=Q)


# --- labels ------------------------------------------------------------------------------------

def item(name, w, h, base, kind="film"):
    def deco(fn):
        ITEMS.append((name, round(w * GROW), round(h * GROW), base, fn, kind)); return fn
    return deco


def noodle(name, base, dark, title, taste, body, accent):
    @item(name, 208, 148, base)
    def _(c):
        rays(c, 0.7, 0.66, accent); bowl(c, 0.7, 0.62, 0.62, body=body)
        c.rect(0, 0, 0.12, 1, dark)
        c.text(title, 0.14, 0.1, 0.97, 0.38, "#fff6df", edge=dark, ew=3, tilt=3)
        c.text("MÌ ĂN LIỀN", 0.15, 0.42, 0.42, 0.52, "#fff6df", "cond", dark, 1); c.text(taste, 0.14, 0.56, 0.44, 0.8, "#fff0b0", "cond", dark, 1)
        c.text("75 g", 0.15, 0.84, 0.28, 0.92, "#ffffff", "cond"); crimp(c, dark, 0.05)


noodle("noodle_a", "#c62a1e", "#7d140f", "BẾP CHỊ BA", "VỊ TÔM\nCHUA CAY", "#1f5f8f", "#dd4a26")
noodle("noodle_b", "#d8941b", "#8a4a10", "ĐÊM MƯA", "VỊ GÀ\nLÁ CHANH", "#8f1f1a", "#e8b033")
noodle("noodle_c", "#2f7d3c", "#17491f", "CHAY AN LÀNH", "NẤM\nRAU CỦ", "#c98b22", "#4a9a4c")
noodle("noodle_d", "#7a2f7a", "#43164a", "BÒ HẦM SA TẾ", "SỢI TO\nNƯỚC ĐẬM", "#1c1c22", "#95469a")


def carton(name, col, title, sub):
    @item(name, 320, 208, "#a5814f", "card")
    def _(c):
        c.rect(0.04, 0.12, 0.96, 0.62, col); c.text(title, 0.08, 0.16, 0.92, 0.45, "#f3e8cc"); c.text(sub, 0.1, 0.47, 0.9, 0.59, "#f3e8cc", "cond")
        c.text("30 GÓI x 75 g", 0.06, 0.68, 0.45, 0.8, col, "cond"); c.text("GIỮ KHÔ - TRÁNH NẮNG", 0.06, 0.83, 0.5, 0.92, col, "cond")
        for i, x in enumerate((0.66, 0.78, 0.9)):
            c.rect(x - 0.05, 0.7, x + 0.05, 0.92, None, 0.01, col, 3)
        c.shape(0.66, 0.81, 0.08, [(0, -1), (0.7, 0), (0.25, 0), (0.25, 0.9), (-0.25, 0.9), (-0.25, 0), (-0.7, 0)], col)
        c.shape(0.78, 0.81, 0.08, [(-0.5, -0.9), (0.5, -0.9), (0.1, 0), (0.1, 0.8), (0.4, 0.95), (-0.4, 0.95), (-0.1, 0.8), (-0.1, 0)], col)
        c.oval(0.9, 0.81, 0.06, 0.06, None, col, 3)


carton("carton_a", "#a32318", "BẾP CHỊ BA", "MÌ ĂN LIỀN - VỊ TÔM CHUA CAY")
carton("carton_c", "#1f5a30", "CHAY AN LÀNH", "MÌ ĂN LIỀN - NẤM RAU CỦ")


@item("fishsauce_a", 176, 128, "#e2d3a6", "paper")
def _(c):
    c.rect(0, 0, 1, 0.2, "#8d1c17"); c.rect(0, 0.86, 1, 1, "#8d1c17"); c.text("NƯỚC MẮM", 0.2, 0.03, 0.8, 0.17, "#f4e7c4")
    c.text("BA LƯỚI", 0.12, 0.22, 0.88, 0.47, "#8d1c17", edge="#f8efd2", ew=2); fish(c, 0.5, 0.63, 0.46, "#2d4f66"); fish(c, 0.24, 0.7, 0.25, "#4d7389"); fish(c, 0.77, 0.7, 0.25, "#4d7389", -1)
    c.text("CÁ CƠM - 40 độ đạm - 500 ml", 0.15, 0.88, 0.85, 0.98, "#f4e7c4", "cond")


@item("fishsauce_b", 176, 128, "#1f4d6b", "paper")
def _(c):
    c.oval(0.5, 0.48, 0.62, 0.4, "#e6dcc0", "#c79a3c", 4); c.text("SÓNG CẠN", 0.2, 0.22, 0.8, 0.44, "#1a3f5b"); fish(c, 0.5, 0.58, 0.4, "#b5402b")
    c.text("nước mắm chấm", 0.3, 0.71, 0.7, 0.8, "#1a3f5b", "regular"); c.text("750 ml", 0.4, 0.9, 0.6, 0.98, "#e6dcc0", "cond")


@item("soy", 176, 128, "#d9b23e", "paper")
def _(c):
    c.rect(0, 0, 1, 0.24, "#33251b"); c.text("NƯỚC TƯƠNG", 0.15, 0.04, 0.85, 0.2, "#efd98a")
    c.text("ĐẬU QUÊ", 0.1, 0.28, 0.9, 0.58, "#4a1d12"); [c.oval(0.3 + i * 0.1, 0.72 + 0.03 * (i % 2), 0.075, 0.055, "#7a4a20" if i % 2 else "#94602c") for i in range(5)]
    c.text("lên men tự nhiên", 0.25, 0.85, 0.75, 0.96, "#4a1d12", "regular")


@item("oil", 192, 192, "#e8c033", "paper")
def _(c):
    c.fade("#f0cf4a", "#cf8f1c"); flower(c, 0.5, 0.64, 0.72, "#f4d92f", "#6a3b14", 16); c.rect(0, 0.08, 1, 0.38, "#2c6b2f")
    c.text("HƯỚNG VƯỜN", 0.08, 0.1, 0.92, 0.27, "#fbf3cf"); c.text("DẦU ĂN THỰC VẬT", 0.15, 0.28, 0.85, 0.36, "#f6e27a", "cond"); c.text("1 LÍT", 0.68, 0.84, 0.95, 0.95, "#5a2c0c")


def drink(name, base, dark, title, sub, mark):
    @item(name, 152, 112, base, "paper")
    def _(c):
        c.fade(base, dark, 0.45, 1); mark(c); c.text(title, 0.08, 0.14, 0.92, 0.5, "#fdf6e4", edge=dark, ew=3, tilt=4); c.text(sub, 0.2, 0.8, 0.8, 0.93, "#fdf6e4", "cond")


drink("cola", "#5a1f1a", "#2c0d0c", "XÁ XỊ SÁU NHỎ", "có ga - 390 ml", lambda c: bubbles(c, 3, 26, "#a5604a"))
drink("orange", "#e07a18", "#a8420d", "CAM CÙ LAO", "nước cam có ga", lambda c: (c.oval(0.5, 0.66, 0.2, 0.2, "#f7b53a"), flower(c, 0.5, 0.66, 0.32, "#fbd98a", "#f7b53a", 9)))
drink("tea", "#3a7d3e", "#1d4a26", "TRÀ HIÊN NHÀ", "trà xanh vị chanh", lambda c: [leaf(c, 0.5, 0.74, 0.36, a, "#8cc152") for a in (-0.5, -1.57, -2.64)])
drink("water", "#2f7fb5", "#164a78", "SUỐI ĐÁ NÂU", "nước uống đóng chai", lambda c: c.shape(0.5, 0.7, 0.22, [(-1.6, 0.5), (-0.7, -0.6), (-0.1, 0), (0.6, -0.9), (1.6, 0.5)], "#cfe3ec"))
drink("energy", "#c9a21a", "#7a1d14", "BỀN SỨC", "nước tăng lực", lambda c: c.shape(0.5, 0.66, 0.3, [(0.1, -0.9), (-0.45, 0.15), (-0.05, 0.15), (-0.15, 0.9), (0.45, -0.2), (0.05, -0.2)], "#b51f17"))


def can(name, base, dark, title, sub, mark):
    @item(name, 144, 176, base, "metal")
    def _(c):
        c.poly([(0, 0.62), (1, 0.4), (1, 1), (0, 1)], dark); mark(c); c.text(title, 0.08, 0.1, 0.92, 0.38, "#fbf3df", edge=dark, ew=3); c.text(sub, 0.2, 0.87, 0.8, 0.96, "#fbf3df", "cond")


can("can_soda", "#2b8f86", "#14524f", "CHANH\nDÂY", "330 ml", lambda c: (c.oval(0.5, 0.64, 0.17, 0.17, "#7a3a6a"), c.oval(0.5, 0.64, 0.13, 0.13, "#efb834"), bubbles(c, 5, 10, "#4a2a12", (0.42, 0.57, 0.58, 0.7))))
can("can_beer", "#d5cdb5", "#244a7a", "BIA\nBẾN ĐÒ", "330 ml", lambda c: c.shape(0.5, 0.64, 0.26, [(-0.9, 0), (0.9, -0.05), (0.6, 0.35), (-0.55, 0.38)], "#c2951f"))
can("can_coffee", "#6a4022", "#2e190d", "CÀ PHÊ\nHẺM 9", "sữa đá - 185 ml", lambda c: (c.oval(0.5, 0.65, 0.15, 0.15, "#e8d9b8"), c.oval(0.5, 0.65, 0.11, 0.11, "#7a4a28")))


@item("milk_a", 192, 104, "#e9e2cd", "metal")
def _(c):
    c.rect(0, 0, 1, 0.14, "#a5251c"); c.rect(0, 0.86, 1, 1, "#a5251c"); calf(c, 0.17, 0.5, 0.62); c.text("BÊ NÂU", 0.33, 0.2, 0.97, 0.56, "#a5251c"); c.text("SỮA ĐẶC CÓ ĐƯỜNG", 0.34, 0.6, 0.96, 0.74, "#3b2a1c", "cond")


@item("milk_b", 192, 104, "#2f5f9a", "metal")
def _(c):
    c.oval(0.24, 0.5, 0.36, 0.36, "#eee6cf"); [c.oval(0.24, 0.5, r, r, None, "#c7b98e", 2) for r in (0.28, 0.18)]; c.text("ĐỒNG CỎ", 0.45, 0.16, 0.97, 0.52, "#f4eed9"); c.text("KEM ĐẶC PHA CÀ PHÊ", 0.45, 0.6, 0.97, 0.74, "#f0d77a", "cond")


@item("sardine", 192, 104, "#c23a1f", "metal")
def _(c):
    fish(c, 0.33, 0.62, 0.6, "#9fb3bd"); fish(c, 0.55, 0.74, 0.5, "#b9c8ce"); c.text("CÁ SỐT CÀ", 0.2, 0.08, 0.95, 0.4, "#fbe9b8"); c.text("BẾN CÁ - 155 g", 0.55, 0.42, 0.95, 0.54, "#fbe9b8", "cond")


def powder(name, base, dark, title, sub, pet):
    @item(name, 208, 256, base)
    def _(c):
        rays(c, 0.5, 0.62, mix_hex(base, "#ffffff", 0.18)); c.oval(0.5, 0.6, 0.3, 0.3, "#f2efe2"); flower(c, 0.5, 0.6, 0.5, pet, "#f0c93a", 8); bubbles(c, 9, 30, "#dff0f4")
        c.rect(0, 0.09, 1, 0.33, dark); c.text(title, 0.06, 0.11, 0.94, 0.31, "#ffffff", tilt=2); c.text(sub, 0.1, 0.82, 0.9, 0.9, "#ffffff", "cond", dark, 2); crimp(c, dark, 0.045)


def mix_hex(a, b, t):
    return "#%02x%02x%02x" % mix(rgb(a), rgb(b), t)


powder("powder_a", "#2f79c0", "#b3231d", "TINH SƯƠNG", "BỘT GIẶT 800 g", "#e58fb0")
powder("powder_b", "#3a9a55", "#14502c", "SẠCH TƯNG", "BỘT GIẶT TAY - 400 g", "#f5f1dc")


def sack(name, base, dark, title, sub, mark, w=144, h=192):
    @item(name, w, h, base)
    def _(c):
        mark(c); c.rect(0, 0.1, 1, 0.4, dark); c.text(title, 0.07, 0.12, 0.93, 0.29, "#fdf5dd"); c.text(sub, 0.12, 0.3, 0.88, 0.38, "#f0dc9a", "cond"); crimp(c, dark, 0.05)


sack("sugar", "#e3ded0", "#a8342a", "ĐƯỜNG MÍA", "cát trắng 1 kg", lambda c: [c.line([(0.2 + i * 0.12, 0.95), (0.26 + i * 0.11, 0.5)], "#7d9a3e", 5) for i in range(6)])
sack("salt", "#d8dfe2", "#2b5f8c", "MUỐI TRẮNG", "i-ốt - 500 g", lambda c: c.shape(0.5, 0.88, 0.3, [(-1, 0), (0, -1.2), (1, 0)], "#fbfbf7"))
sack("msg", "#eadfb0", "#b5271f", "NGỌT BẾP", "bột ngọt 454 g", lambda c: bowl(c, 0.5, 0.68, 0.36))
sack("coffee", "#4a2a18", "#8a1f17", "GÁC TRỌ", "cà phê rang xay", lambda c: [(c.oval(0.2 + 0.15 * (i % 5), 0.52 + 0.12 * (i // 5), 0.055, 0.035, "#8a5a34"), c.line([(0.17 + 0.15 * (i % 5), 0.52 + 0.12 * (i // 5)), (0.23 + 0.15 * (i % 5), 0.52 + 0.12 * (i // 5))], "#2c170c", 2)) for i in range(15)])
sack("rice_bag", "#d9d2ba", "#256b36", "THƠM DẺO", "gạo mới 5 kg", lambda c: [leaf(c, 0.5, 0.95, 0.42, a, "#c39a2c") for a in (-1.0, -1.3, -1.6, -1.9, -2.2)])
sack("snack_a", "#e2561c", "#8f1f12", "PHỒNG TÔM", "giòn rụm", lambda c: [c.oval(0.3 + 0.2 * (i % 3), 0.55 + 0.13 * (i // 3), 0.075, 0.06, "#f6d79a", "#d99a4a", 2) for i in range(9)], 160, 208)
sack("snack_b", "#f0c22e", "#2a6b35", "KHOAI LÁT", "vị rong biển", lambda c: [c.oval(0.28 + 0.22 * (i % 3), 0.56 + 0.15 * (i // 3), 0.085, 0.055, "#fbe9a0", "#c9861f", 2) for i in range(8)], 160, 208)
sack("snack_c", "#3a78b8", "#7a1d5a", "BẮP QUE", "phô mai", lambda c: [c.line([(0.15 + 0.1 * i, 0.9), (0.25 + 0.08 * i, 0.5 + 0.05 * (i % 2))], "#f5c04a", 9) for i in range(7)], 160, 208)
sack("snack_d", "#c5b8d8", "#4a3a82", "BÁNH GẠO", "ngọt dịu", lambda c: [c.oval(0.32 + 0.36 * (i % 2), 0.58 + 0.2 * (i // 2), 0.1, 0.08, "#f6eedd", "#d9c7a0", 3) for i in range(4)], 160, 208)


def carton_box(name, base, dark, title, sub, w=240, h=144):
    @item(name, w, h, base, "card")
    def _(c):
        c.poly([(0, 0), (0.7, 0), (0.45, 1), (0, 1)], dark); c.text(title, 0.05, 0.15, 0.95, 0.52, "#fff7e0", edge=dark, ew=3); c.text(sub, 0.08, 0.68, 0.75, 0.85, "#fff7e0", "cond", dark, 1)


carton_box("biscuit_a", "#c9962c", "#8c3a16", "QUY BƠ ĐẦU NGÕ", "bánh quy bơ sữa 300 g"); carton_box("biscuit_b", "#b03a55", "#5f1830", "XỐP CHÚ TƯ", "bánh xốp nhân dâu")
carton_box("coil", "#3f7a3c", "#163f24", "NHANG MUỖI\nĐÊM YÊN", "10 khoanh", 160, 144); carton_box("toothpaste", "#e8e8e2", "#c0302a", "RĂNG CHẮC", "kem đánh răng", 224, 72); carton_box("soap", "#d98fa5", "#8f3a5c", "XÀ BÔNG LỤA", "hương bưởi", 160, 96)
carton_box("tea_box", "#8a2a1c", "#4a120c", "TRÀ LÀI\nBÀ NGOẠI", "trà ướp hoa 100 g", 144, 176)


@item("tissue", 224, 168, "#dfe7ea")
def _(c):
    c.rect(0, 0.3, 1, 0.68, "#5a94b8"); c.text("MÂY MỀM", 0.08, 0.33, 0.92, 0.56, "#ffffff"); c.text("giấy vệ sinh 10 cuộn", 0.2, 0.57, 0.8, 0.66, "#ffffff", "cond"); [c.oval(0.1 + i * 0.2, 0.14, 0.12, 0.1, "#c9d3d6", "#a9b7bc", 2) for i in range(5)]; [c.oval(0.1 + i * 0.2, 0.85, 0.12, 0.1, "#c9d3d6", "#a9b7bc", 2) for i in range(5)]


def bottle(name, base, dark, title, sub):
    @item(name, 104, 168, base, "paper")
    def _(c):
        c.fade(base, dark, 0.4, 1); [leaf(c, 0.5, 0.78, 0.2, a, mix_hex(base, "#ffffff", 0.45)) for a in (-0.4, -1.1, -2.0, -2.7)]; c.text(title, 0.06, 0.12, 0.94, 0.42, "#ffffff", edge=dark, ew=2); c.text(sub, 0.15, 0.85, 0.85, 0.94, "#ffffff", "cond")


bottle("shampoo_a", "#5a3a26", "#24140c", "BỒ KẾT\nNHÀ", "dầu gội"); bottle("shampoo_b", "#c25a86", "#7a2350", "MƯỢT\nTÓC", "dầu gội"); bottle("dish", "#b9b52a", "#4c7a20", "CHÉN\nBÓNG", "nước rửa chén")


def sachet(name, base, dark, title, dot):
    @item(name, 80, 104, base)
    def _(c):
        c.oval(0.5, 0.68, 0.18, 0.18, dot); c.oval(0.42, 0.62, 0.05, 0.05, "#ffffff"); c.text(title, 0.06, 0.12, 0.94, 0.45, "#ffffff", edge=dark, ew=2); crimp(c, dark, 0.07)


sachet("sachet_a", "#6b3f22", "#2e170b", "BỒ KẾT\nNHÀ", "#a87442"); sachet("sachet_b", "#c9447c", "#7a1c48", "MƯỢT\nTÓC", "#f0b4cc"); sachet("sachet_c", "#2f7fb5", "#153f6b", "MÁT\nDỊU", "#a9dcea")
sachet("sachet_d", "#d9a01c", "#8a3a10", "KẸO\nDỪA", "#f3ecd6"); sachet("sachet_e", "#b8321f", "#5e120c", "KẸO\nME", "#7a4420"); sachet("sachet_f", "#3d8f45", "#16492a", "BẠC HÀ", "#c4ecc2")


# --- signs, dials, boards -----------------------------------------------------------------------

@item("header", 512, 128, "#1f5f9e", "film")
def _(c):
    c.fade("#2f7fc4", "#123f78"); bubbles(c, 21, 40, "#6fb0dc"); c.text("NƯỚC GIẢI KHÁT", 0.04, 0.14, 0.96, 0.66, "#ffffff", edge="#0f2f5a", ew=4); c.text("MÁT LẠNH - MỜI TỰ LẤY", 0.25, 0.71, 0.75, 0.88, "#ffe27a", "cond")


@item("prices", 336, 448, "#26382f", "board")
def _(c):
    c.rect(0, 0, 1, 1, "#26382f", 0, "#8a6236", 8); c.text("BẢNG GIÁ", 0.12, 0.04, 0.88, 0.15, "#f0e9d2")
    rows = [("Mì gói", "5"), ("Trứng gà (chục)", "32"), ("Gạo thơm (kg)", "19"), ("Nước mắm", "45"), ("Dầu ăn", "52"), ("Đường (kg)", "24"), ("Đá cục (bịch)", "3"), ("Nước suối", "6"), ("Pin con", "8"), ("Đèn cầy", "4")]
    for i, (a, b) in enumerate(rows):
        y = 0.19 + i * 0.07; c.text(a, 0.07, y, 0.66, y + 0.052, "#e6e1cf", "regular", align="left"); c.text(b + ".000", 0.68, y, 0.93, y + 0.052, "#f0d06a", "regular", align="left")
    c.text("Hỏi giá trước khi mua", 0.15, 0.905, 0.85, 0.955, "#e09a8a", "regular"); c.hand(5, 7)


@item("no_credit", 272, 160, "#a88655", "card")
def _(c):
    c.text("HÔM NAY\nMIỄN BÁN THIẾU", 0.05, 0.08, 0.95, 0.72, "#23201c"); c.text("mai cũng vậy", 0.3, 0.75, 0.75, 0.92, "#8d1f17", "regular"); c.hand(8, 12)


@item("take_free", 272, 160, "#b59667", "card")
def _(c):
    c.text("ĐỒ CÒN DÙNG ĐƯỢC\nCỨ LẤY", 0.05, 0.08, 0.95, 0.66, "#8d1f17"); c.text("nhớ kéo cửa lại - Cô Mận", 0.12, 0.72, 0.9, 0.9, "#23201c", "regular"); c.hand(9, 12)


@item("cardboard", 288, 208, "#a88655", "card")
def _(c):
    for i in range(0, c.w, 7 * Q):
        c.d.line((i, 0, i, c.h), fill=rgb("#a17f4f"), width=Q)
    for x in (0.0, 0.92):
        c.rect(x, 0.03, x + 0.08, 0.2, "#c2b48c")


@item("medicine", 256, 320, "#cfcdbf", "paint")
def _(c):
    c.rect(0.03, 0.02, 0.97, 0.98, None, 0.02, "#a8a698", 3); c.rect(0.2, 0.09, 0.8, 0.2, "#2b7a4a"); c.text("TỦ THUỐC", 0.23, 0.1, 0.77, 0.19, "#f4f2e4")
    c.rect(0.42, 0.3, 0.58, 0.7, "#2b7a4a"); c.rect(0.25, 0.42, 0.75, 0.57, "#2b7a4a"); c.text("Dùng xong để lại chỗ cũ", 0.12, 0.78, 0.88, 0.85, "#4a4a40", "regular")


@item("breaker", 256, 128, "#d8b02a", "paint")
def _(c):
    c.rect(0.02, 0.04, 0.98, 0.96, None, 0.05, "#1d1b16", 4); c.text("CẦU DAO CỬA CUỐN", 0.3, 0.14, 0.94, 0.42, "#1d1b16", "cond"); c.text("GIỮ TAY ĐỂ KÉO CỬA", 0.3, 0.55, 0.94, 0.8, "#8d1f17", "cond")
    c.shape(0.17, 0.54, 0.27, [(0, -1.2), (0.95, 0.75), (-0.95, 0.75)], "#1d1b16"); c.shape(0.17, 0.55, 0.19, [(0, -1.1), (0.88, 0.72), (-0.88, 0.72)], "#d8b02a"); c.shape(0.17, 0.56, 0.13, [(0.1, -0.9), (-0.45, 0.15), (-0.05, 0.15), (-0.15, 0.9), (0.45, -0.2), (0.05, -0.2)], "#1d1b16")


@item("dial_scale", 224, 224, "#d9d6c8", "paint")
def _(c):
    c.oval(0.5, 0.5, 0.49, 0.49, "#ddd9ca", "#7d1a16", 5)
    for i in range(50):
        a = i / 50 * 2 * math.pi - math.pi / 2; r = 0.36 if i % 5 == 0 else 0.41
        c.line([(0.5 + r * math.cos(a), 0.5 + r * math.sin(a)), (0.5 + 0.45 * math.cos(a), 0.5 + 0.45 * math.sin(a))], "#1d1d1d", 2.4 if i % 5 == 0 else 1.2)
    for i in range(10):
        a = i / 10 * 2 * math.pi - math.pi / 2; x, y = 0.5 + 0.29 * math.cos(a), 0.5 + 0.29 * math.sin(a); c.text(str(i), x - 0.05, y - 0.045, x + 0.05, y + 0.045, "#1d1d1d")
    c.text("10 kg", 0.4, 0.62, 0.6, 0.7, "#7d1a16", "cond")


@item("dial_clock", 224, 224, "#e2dfd0", "paint")
def _(c):
    c.oval(0.5, 0.5, 0.49, 0.49, "#e2dfd0")
    for i in range(12):
        a = (i + 1) / 12 * 2 * math.pi - math.pi / 2; x, y = 0.5 + 0.38 * math.cos(a), 0.5 + 0.38 * math.sin(a); c.text(str(i + 1), x - 0.06, y - 0.05, x + 0.06, y + 0.05, "#1b1b1b")
    c.line([(0.5, 0.5), (0.36, 0.36)], "#141414", 7); c.line([(0.5, 0.5), (0.53, 0.13)], "#141414", 4.5); c.line([(0.5, 0.55), (0.62, 0.8)], "#a3241c", 2); c.oval(0.5, 0.5, 0.025, 0.025, "#141414")


@item("bloc", 176, 256, "#e6e0cd", "paper")
def _(c):
    c.rect(0, 0, 1, 0.2, "#a3241c"); c.text("THÁNG MƯỜI", 0.08, 0.04, 0.92, 0.16, "#f7ecd0"); c.text("26", 0.12, 0.23, 0.88, 0.7, "#a3241c"); c.text("THỨ HAI", 0.2, 0.73, 0.8, 0.82, "#23201c")
    c.text("Bán anh em xa\nmua láng giềng gần", 0.1, 0.85, 0.9, 0.96, "#23201c", "regular")


@item("ammo", 192, 96, "#4a4f34", "paint")
def _(c):
    c.text("ĐẠN", 0.08, 0.12, 0.5, 0.62, "#d9c98a"); c.text("CHIA ĐỀU", 0.08, 0.68, 0.5, 0.9, "#d9c98a", "cond"); [c.rect(0.58 + i * 0.12, 0.2, 0.64 + i * 0.12, 0.8, "#d9c98a", 0.1) for i in range(3)]


for _i, _p in enumerate(("5.000", "12.000", "19.000", "45.000")):
    def _tag(c, p=_p, i=_i):
        c.rect(0, 0, 1, 0.24, ("#b3281e", "#256b36")[i % 2]); c.text(p + "đ", 0.06, 0.28, 0.94, 0.94, "#23201c", "cond")
    item("tag_%d" % _i, 88, 48, "#e6dc9a", "paper")(_tag)

# Plain colours: bottle glass, liquids, caps, foil.
PATCH = {"amber": ("#4a210b", "glass"), "sauce": ("#1c0d08", "glass"), "oilgold": ("#c98f1e", "glass"), "clearblue": ("#9fbccb", "glass"), "greenglass": ("#1d4a2c", "glass"), "cola_b": ("#200c08", "glass"), "orange_b": ("#c9661a", "glass"),
         "cap_red": ("#a3241c", "film"), "cap_blue": ("#28609c", "film"), "cap_white": ("#d5d2c6", "film"), "cap_yellow": ("#d0a224", "film"), "cap_green": ("#2d7a40", "film"), "foil": ("#b3b7b8", "metal"), "gold_top": ("#b08a3a", "metal"),
         "dark": ("#17130f", "card"), "kraft": ("#96744a", "card"), "wall_glow": ("#dbe8ee", "paint"), "pvc": ("#c9c6ba", "paint")}
for _n, (_c, _k) in PATCH.items():
    item(_n, 60, 60, _c, _k)(lambda c: None)


def pack():
    """Rows by height, 6 px apart."""
    rects, gap = {}, 6
    x = y = gap; row = 0
    for name, w, h, *_ in sorted(ITEMS, key=lambda t: (-t[2], -t[1])):
        if x + w + gap > S:
            x, y, row = gap, y + row + gap, 0
        rects[name] = (x, y, w, h); x += w + gap; row = max(row, h)
    print("atlas used to", y + row, "of", S)
    assert y + row + gap <= S
    return rects


def noise(rng, w, h, cells, stretch=1):
    n = rng.random((max(2, cells), max(2, int(cells * w / h * stretch)))).astype(np.float32)
    return np.clip(cv2.resize(n, (w, h), interpolation=cv2.INTER_CUBIC), 0, 1)


def main(out, sheet="K01", copies=None):
    os.makedirs(out, exist_ok=True)
    rects = pack()
    bc = np.full((S, S, 3), 0.3, np.float32); ht = np.zeros((S, S), np.float32); mos = np.zeros((S, S, 4), np.float32); mos[..., 1] = 1; mos[..., 3] = 0.4
    SM = {"film": 0.5, "card": 0.2, "paper": 0.4, "metal": 0.62, "paint": 0.42, "glass": 0.9, "board": 0.25}
    for i, (name, w, h, base, fn, kind) in enumerate(ITEMS):
        c = Card(w, h, base); fn(c)
        painted = os.path.join(out, "labels", name + ".png")     # the artist's label, if there is one, instead of the drawn one
        if os.path.exists(painted):
            c.im = Image.open(painted).convert("RGB")
        elif copies:                                   # hand the drawn ones out as a starting point
            os.makedirs(copies, exist_ok=True); c.im.save(os.path.join(copies, name + ".png"))
        a = cv2.resize(np.asarray(c.im), (w, h), interpolation=cv2.INTER_AREA).astype(np.float32) / 255
        rng = np.random.default_rng(500 + i)
        big, mid, fine = noise(rng, w, h, 3), noise(rng, w, h, 14), noise(rng, w, h, max(8, h // 3))
        a = a * 0.86 + 0.012                                       # shop goods under a tube: no pure white, no black
        grey = a.mean(2, keepdims=True); a = grey + (a - grey) * 0.9
        a *= (0.94 + 0.12 * mid)[..., None]
        yy = np.linspace(0, 1, h, dtype=np.float32)[:, None]
        dust = np.clip(0.55 * big + 0.35 * fine - 0.35 + 0.25 * np.maximum(0, yy - 0.7), 0, 1) * (0.32 if kind != "glass" else 0.12)
        a = a * (1 - dust[..., None]) + np.array((0.34, 0.31, 0.26), np.float32) * dust[..., None]
        height = 0.12 * fine
        if kind == "film":
            wr = noise(rng, w, h, 5, 0.6) * 1.6 + np.abs(noise(rng, w, h, 8) - 0.5) * 2.2; height = height * 0.3 + wr * 1.5; a *= (0.93 + 0.12 * np.abs(noise(rng, w, h, 8) - 0.5) * 2)[..., None]
        elif kind == "card":
            height += np.abs(noise(rng, w, h, 5) - 0.5) * 1.2; edge = np.minimum.reduce(np.broadcast_arrays(yy * h, (1 - yy) * h, np.arange(w)[None] + 1.0, w - np.arange(w)[None] + 0.0)); worn = np.clip(1 - edge / 5, 0, 1) * mid; a = a * (1 - 0.5 * worn[..., None]) + 0.5 * worn[..., None] * np.array((0.5, 0.42, 0.3))
        x, y, *_ = rects[name]; g = 3
        bc[y - g:y + h + g, x - g:x + w + g] = cv2.copyMakeBorder(a.astype(np.float32), g, g, g, g, cv2.BORDER_REPLICATE)
        ht[y - g:y + h + g, x - g:x + w + g] = cv2.copyMakeBorder(cv2.GaussianBlur(height.astype(np.float32), (0, 0), 1.2), g, g, g, g, cv2.BORDER_REPLICATE)
        m = mos[y - g:y + h + g, x - g:x + w + g]
        m[..., 0] = 0.8 if name in ("foil", "gold_top") else 0; m[..., 3] = cv2.copyMakeBorder(np.clip(SM[kind] - 0.55 * dust - 0.1 * mid, 0.05, 0.95).astype(np.float32), g, g, g, g, cv2.BORDER_REPLICATE)
    gy, gx = np.gradient(ht); n = np.dstack((-gx * 1.3, gy * 1.3, np.ones_like(gx))); n /= np.linalg.norm(n, axis=2, keepdims=True)
    # Steps between neighbours are not relief.
    save = lambda a, k: Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)).save(os.path.join(out, "T_Env_%s_%s.png" % (sheet, k)))
    save(bc, "BC"); save(n * 0.5 + 0.5, "N"); save(mos, "MOS")
    json.dump({"size": S, "rects": rects}, open(os.path.join(out, "rects.json"), "w"), indent=0)
    print(len(ITEMS), "labels")


if __name__ == "__main__":
    main(sys.argv[1], copies=sys.argv[2] if len(sys.argv) > 2 else None)
