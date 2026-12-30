"""Printed sheet of the karaoke house (piece P07): signs, papers, light boxes, faces of the machines, cut-out things.

    python -I tools/blender/karaoke_sheet.py [output folder]          default: .tmp/asset-work/stage/karaoke/tex

Every name, price, song and picture is made up and drawn here. Fonts (all OFL): Be Vietnam Pro, Barlow Condensed, Anton, Bungee,
Pacifico (TPA-549), Lobster (TPA-550). The three landscapes behind the posters belong to TPA-500 (pictures of the project).
Writes T_Env_Karaoke_{BC,N,MOS}.png (BC with alpha for the cut-outs) and rects.json (pixels at 2048, origin top left).
"""
import json
import math
import os
import sys

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

sys.stdout.reconfigure(encoding="utf-8")
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import stage_textures as T  # noqa: E402
from karaoke_plan import DOORS_X, DOORS_Z, ROOMS  # noqa: E402
from stage_textures import Q, flower, leaf, mix, rgb  # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
GOC = ROOT if os.path.isdir(os.path.join(ROOT, ".tmp", "asset-staging")) else os.path.abspath(os.path.join(ROOT, "..", "..", ".."))
T.FONTS = os.path.join(GOC, ".tmp", "asset-staging", "downloads", "googlefonts")
T.FILES.update(anton="anton/Anton-Regular.ttf", bungee="bungee/Bungee-Regular.ttf", pacifico="pacifico/Pacifico-Regular.ttf", lobster="lobster/Lobster-Regular.ttf")
RAW = os.path.join(GOC, ".tmp", "v07", "anh-ai", "raw")
S = 2048
ITEMS = []


def item(name, w, h, base="#ffffff", kind="paper"):
    """kind: paper, card, film, paint, metal (dirt and gloss); glow (kept clean, also used as light); cut (with alpha)."""
    def deco(fn):
        ITEMS.append((name, w, h, base, fn, kind)); return fn
    return deco


class Card(T.Card):
    def rect(self, x0, y0, x1, y1, c, r=0, line=None, lw=0):
        super().rect(x0, y0, x1, y1, c, r, line, max(1, round(lw * Q)) / Q if lw else 0)

    def oval(self, x, y, rx, ry, c, line=None, lw=0):
        super().oval(x, y, rx, ry, c, line, max(1, round(lw * Q)) / Q if lw else 0)


class Cut(Card):
    def __init__(self, w, h, base):
        super().__init__(w, h, base)
        self.im = Image.new("RGBA", (self.w, self.h), rgb(base) + (0,)); self.d = ImageDraw.Draw(self.im)


def photo(c, name, x0=0.0, y0=0.0, x1=1.0, y1=1.0, dark=1.0, sat=1.2):
    """A landscape of the project, cropped to fill the box."""
    im = Image.open(os.path.join(RAW, name + ".png")).convert("RGB")
    w, h = int((x1 - x0) * c.w), int((y1 - y0) * c.h)
    k = max(w / im.width, h / im.height); im = im.resize((int(im.width * k) + 1, int(im.height * k) + 1), Image.LANCZOS)
    im = im.crop(((im.width - w) // 2, (im.height - h) // 2, (im.width - w) // 2 + w, (im.height - h) // 2 + h))
    a = np.asarray(im, np.float32); g = a.mean(2, keepdims=True); a = np.clip((g + (a - g) * sat) * dark, 0, 255)
    c.im.paste(Image.fromarray(a.astype(np.uint8)), (int(x0 * c.w), int(y0 * c.h))); c.d = ImageDraw.Draw(c.im)


def mic(c, x, y, s, tilt, head="#d8d8de", body="#23232a", ring="#e9b83a"):
    """x, y: middle of the head; s: length in label heights."""
    a = math.radians(tilt); u, v = (math.sin(a), math.cos(a)), (math.cos(a), -math.sin(a))
    p = lambda f, g: (f * u[0] + g * v[0], f * u[1] + g * v[1])
    c.shape(x, y, s, [p(0.1, -0.12), p(0.1, 0.12), p(1.0, 0.065), p(1.0, -0.065)], body)
    c.shape(x, y, s, [p(0.08, -0.15), p(0.08, 0.15), p(0.16, 0.15), p(0.16, -0.15)], ring)
    c.oval(x, y, 0.17 * s, 0.17 * s, head)
    for k in range(-2, 3):
        q = 0.062 * k
        r = math.sqrt(max(0, 0.165 ** 2 - q * q))
        for e in (u, v):
            f = v if e is u else u
            c.line([(x + (e[0] * -r + f[0] * q) * s * c.h / c.w, y + (e[1] * -r + f[1] * q) * s), (x + (e[0] * r + f[0] * q) * s * c.h / c.w, y + (e[1] * r + f[1] * q) * s)], "#8b8b95", 0.7)


def note(c, x, y, s, col, double=False):
    k = c.h / c.w
    if double:
        c.shape(x, y, s, [(-0.26, -0.5), (0.34, -0.62), (0.34, -0.46), (-0.26, -0.34)], col)
        for dx, dy in ((-0.26, 0), (0.29, -0.12)):
            c.shape(x, y, s, [(dx, -0.45 + dy * 0.6), (dx + 0.055, -0.45 + dy * 0.6), (dx + 0.055, 0.36 + dy), (dx, 0.36 + dy)], col); c.oval(x + (dx - 0.06) * s * k, y + (0.38 + dy) * s, 0.13 * s, 0.095 * s, col)
    else:
        c.shape(x, y, s, [(0.06, -0.5), (0.115, -0.5), (0.115, 0.36), (0.06, 0.36)], col); c.oval(x, y + 0.38 * s, 0.13 * s, 0.095 * s, col)
        c.shape(x, y, s, [(0.115, -0.5), (0.34, -0.26), (0.30, -0.02), (0.25, -0.2), (0.115, -0.32)], col)


def star(c, x, y, s, col, n=5, inner=0.42, turn=0.0):
    c.shape(x, y, s, [(math.sin(turn + math.pi * i / n) * (1 if i % 2 == 0 else inner), -math.cos(turn + math.pi * i / n) * (1 if i % 2 == 0 else inner)) for i in range(2 * n)], col)


def glowing(c, draw, radius, strength=0.9):
    """Draws on a layer of its own and lays the light of it around it."""
    lay = Image.new("RGB", c.im.size); old, c.im = c.im, lay; c.d = ImageDraw.Draw(c.im)
    draw(c)
    core = np.asarray(c.im, np.float32); soft = np.asarray(c.im.filter(ImageFilter.GaussianBlur(radius * Q)), np.float32) * strength + np.asarray(c.im.filter(ImageFilter.GaussianBlur(radius * Q * 0.35)), np.float32) * strength * 0.6
    c.im = Image.fromarray(np.clip(np.maximum(np.asarray(old, np.float32) + soft, core), 0, 255).astype(np.uint8)); c.d = ImageDraw.Draw(c.im)


def beer(c, x, y, s, col="#6d3411", label="#e8d9b0"):
    k = [(-0.10, 0.5), (0.10, 0.5), (0.10, -0.08), (0.045, -0.26), (0.045, -0.48), (-0.045, -0.48), (-0.045, -0.26), (-0.10, -0.08)]
    c.shape(x, y, s, k, col); c.shape(x, y, s, [(-0.10, 0.36), (0.10, 0.36), (0.10, 0.06), (-0.10, 0.06)], label); c.shape(x, y, s, [(-0.05, -0.44), (0.05, -0.44), (0.05, -0.52), (-0.05, -0.52)], "#d9b13c")


def fruit(c, x, y, s):
    k = c.h / c.w
    c.oval(x, y + 0.32 * s, 0.62 * s, 0.13 * s, "#e9e4da"); c.oval(x, y + 0.29 * s, 0.52 * s, 0.10 * s, "#cfc7b8")
    for i, (dx, dy, r, col) in enumerate(((-0.34, 0.12, 0.17, "#d2301f"), (0.0, 0.10, 0.18, "#f09a1c"), (0.34, 0.12, 0.17, "#7eb23a"), (-0.17, -0.10, 0.16, "#f2c628"), (0.18, -0.10, 0.17, "#c9213a"))):
        c.oval(x + dx * s * k, y + dy * s, r * s, r * s, col); c.oval(x + (dx - 0.05) * s * k, y + (dy - 0.06) * s, 0.035 * s, 0.05 * s, "#fff1d8")
    for t in np.linspace(-0.5, 0.5, 9):
        c.oval(x + (0.42 + 0.06 * math.cos(t * 9)) * s * k, y + (-0.16 + t * 0.30) * s, 0.055 * s, 0.055 * s, "#4e2a6a")


# --- papers and boards ---------------------------------------------------------------------------------------

@item("menu", 330, 460, "#1b1020", "film")
def _(c):
    c.fade("#3a1140", "#120a18"); c.rect(0.03, 0.022, 0.97, 0.978, None, 0.02, "#d8a94a", 2)
    c.text("Ngõ Nhỏ", 0.1, 0.03, 0.9, 0.15, "#ff8fc6", "pacifico"); c.text("KARAOKE GIA ĐÌNH", 0.25, 0.145, 0.75, 0.175, "#ffd98a", "cond")
    y = 0.205
    for head, rows in (("GIỜ HÁT (1 GIỜ)", (("10h - 17h", "80.000"), ("17h - 24h", "140.000"), ("Phòng V.I.P", "300.000"), ("Lễ, Tết", "+ 20%"))),
                       ("ĐỒ UỐNG", (("Bia Bến Đò (lon)", "15.000"), ("Bia Bến Đò (chai)", "18.000"), ("Nước ngọt", "12.000"), ("Trà đá", "3.000"), ("Khăn lạnh", "2.000"))),
                       ("MỒI", (("Khô mực nướng", "90.000"), ("Đậu phộng rang", "20.000"), ("Trái cây dĩa lớn", "120.000"), ("Mì xào hải sản", "60.000"), ("Lẩu mang vào", "phụ thu")))):
        c.text(head, 0.09, y, 0.91, y + 0.034, "#ffcf5a", "cond", align="left"); y += 0.043
        c.line([(0.09, y - 0.003), (0.91, y - 0.003)], "#8c6a34", 0.8)
        for a, b in rows:
            c.text(a, 0.10, y, 0.62, y + 0.029, "#f1e4d3", "regular", align="left"); c.text(b, 0.66, y, 0.90, y + 0.029, "#ffd98a", "cond"); y += 0.0385
        y += 0.012
    c.text("Cảm ơn quý khách - Hẹn gặp lại!", 0.12, 0.925, 0.88, 0.96, "#ff8fc6", "lobster")


@item("rules", 270, 372, "#efe7cf")
def _(c):
    c.rect(0, 0, 1, 0.15, "#1f3f86"); c.text("NỘI QUY PHÒNG HÁT", 0.05, 0.03, 0.95, 0.12, "#ffe9a8")
    y = 0.18
    for i, s in enumerate(("Giữ cửa phòng luôn đóng.", "Không hút thuốc trong phòng lạnh.", "Không đứng, nhảy lên ghế và bàn kính.", "Không tự rút dây, chỉnh âm-li.", "Vỡ micro đền 800.000 đ một cây.", "Không mang bia rượu từ ngoài vào.", "Say xin mời ở lại, quán gọi xe ôm.", "Trẻ em phải có người lớn đi cùng.")):
        c.text("%d." % (i + 1), 0.05, y, 0.12, y + 0.055, "#a3241c", "cond"); c.text(s, 0.14, y, 0.95, y + 0.055, "#23242a", "regular", align="left"); y += 0.078
    c.text("Quán chỉ mong khách hát vui, về khỏe.", 0.08, 0.83, 0.92, 0.875, "#a3241c", "lobster"); c.text("CHỦ QUÁN", 0.6, 0.89, 0.92, 0.93, "#23242a", "cond")
    c.line([(0.62, 0.965), (0.68, 0.94), (0.72, 0.975), (0.78, 0.94), (0.86, 0.96), (0.9, 0.95)], "#28407a", 1.6)


@item("pccc", 236, 326, "#c4211b", "paint")
def _(c):
    c.rect(0.03, 0.022, 0.97, 0.978, None, 0, "#f3ead8", 2); c.text("KHI CÓ CHÁY", 0.08, 0.04, 0.92, 0.14, "#fff2d8")
    y = 0.18
    for i, s in enumerate(("Bình tĩnh, báo cho cả quán\nbiết bằng loa, chuông.", "Ngắt cầu dao điện ở\nlối nhân viên.", "Dùng bình bột dập lửa\nkhi lửa còn nhỏ.", "Cúi thấp, men tường ra\nlối thoát phía sau.")):
        c.oval(0.13, y + 0.055, 0.045, 0.045, "#fff2d8"); c.text(str(i + 1), 0.08, y + 0.02, 0.18, y + 0.09, "#c4211b"); c.text(s, 0.24, y, 0.95, y + 0.115, "#fff2d8", "cond", align="left"); y += 0.152
    c.rect(0.08, 0.81, 0.92, 0.94, "#fff2d8", 0.02); c.text("GỌI CỨU HỎA 114", 0.12, 0.83, 0.88, 0.92, "#c4211b")


@item("exitplan", 330, 248, "#f3f1e6", "film")
def _(c):
    """The real lines of the house, so whoever reads it knows the way."""
    x0, x1, z0, z1 = -12.4, 12.4, 6.4, 53.6
    P = lambda x, z: (0.05 + (z - z0) / (z1 - z0) * 0.9, 0.30 + (x - x0) / (x1 - x0) * 0.62)
    c.rect(0, 0, 1, 0.15, "#1c7a44"); c.text("SƠ ĐỒ THOÁT HIỂM", 0.05, 0.02, 0.62, 0.13, "#ffffff"); c.text("TẦNG TRỆT", 0.68, 0.04, 0.95, 0.11, "#d8f3df", "cond")
    way = {"L", "C1", "C2", "C3", "B", "S", "T", "K"}
    for n, a, b, d, e in ROOMS:
        (u, v), (r, s) = P(a, d), P(b, e); c.rect(u, v, r, s, "#cfe8cf" if n in way else "#ffffff", 0, "#3a3d40", 1.6)
    for z, a, b, _ in DOORS_X:
        c.line([P(a + 0.1, z), P(b - 0.1, z)], "#f3f1e6", 2.6)
    for x, a, b, _ in DOORS_Z:
        c.line([P(x, a + 0.1), P(x, b - 0.1)], "#f3f1e6", 2.6)
    for n, a, b, d, e in ROOMS:
        if n[0] == "R":
            u, v = P((a + b) / 2, (d + e) / 2); c.text(n[1], u - 0.03, v - 0.05, u + 0.03, v + 0.05, "#3a3d40")
    for pts in ([(-3.6, 12), (-3.6, 31.6), (3.6, 31.6), (3.6, 49.5), (0, 49.5), (0, 53)], [(10.3, 16), (10.3, 31.6)], [(-8.6, 32), (-8.6, 52.6)]):
        c.line([P(*p) for p in pts], "#1c9a4e", 2.4)
    for x, z in ((0, 53), (-8.6, 52.9)):
        u, v = P(x, z); c.shape(u, v, 0.05, [(-1, -0.8), (0.9, 0), (-1, 0.8)], "#1c9a4e")
    c.text("BẠN Ở ĐÂY", 0.05, 0.18, 0.25, 0.24, "#c4211b", "cond"); u, v = P(0.6, 13); c.oval(u, v, 0.03, 0.03, "#c4211b"); c.line([(0.15, 0.25), (u, v)], "#c4211b", 1.2)
    c.text("Mũi tên xanh: đường ra ngõ sau", 0.45, 0.18, 0.95, 0.24, "#23242a", "regular")


@item("songpages", 400, 280, "#f1ecda")
def _(c):
    songs = (("50121", "Bến Sương Đêm Vắng"), ("50124", "Mưa Trên Mái Tôn"), ("50129", "Chiều Qua Cầu Ván"), ("50134", "Người Gõ Cửa Lúc Nửa Đêm"), ("50138", "Con Kinh Ngày Cưới"), ("50141", "Áo Mưa Đôi"), ("50147", "Hẻm Nhỏ Mưa Bay"),
             ("50150", "Xe Ôm Về Muộn"), ("50152", "Chuyến Xe Không Về"), ("50157", "Tháng Chạp Xa Nhà"), ("50161", "Ly Trà Đá Cuối Phố"), ("50168", "Đèn Dầu Trước Ngõ"), ("50170", "Má Ơi Con Về"), ("50173", "Tiếng Guốc Cuối Hẻm"),
             ("50176", "Trăng Rớt Xuống Ao"), ("50180", "Cây Vú Sữa Sau Nhà"), ("50184", "Hẹn Em Mùa Nước Nổi"), ("50189", "Gửi Anh Hàng Hủ Tiếu"), ("50190", "Mùa Cúp Điện"), ("50193", "Còn Thương Thì Về"))
    for k in range(2):
        x = 0.03 + 0.5 * k
        c.rect(x, 0.03, x + 0.44, 0.10, ("#b3246a", "#24509c")[k]); c.text(("NHẠC TRỮ TÌNH", "NHẠC MƯA NHẠC BUỒN")[k], x + 0.02, 0.035, x + 0.42, 0.095, "#fff3dc", "cond")
        for i in range(10):
            n, s = songs[k * 10 + i]; y = 0.125 + i * 0.083
            if i % 2:
                c.rect(x, y - 0.008, x + 0.44, y + 0.072, "#e2dcc6")
            c.text(n, x + 0.01, y, x + 0.095, y + 0.062, "#a3241c", "cond"); c.text(s, x + 0.11, y, x + 0.43, y + 0.062, "#23242a", "regular", align="left")
    c.rect(0.495, 0, 0.505, 1, "#b7ae96"); c.oval(0.80, 0.72, 0.09, 0.09, None, "#b98f52", 2)
    c.line([(0.12, 0.372), (0.40, 0.372)], "#2c49a8", 1.6)


@item("songcover", 190, 262, "#7a1640", "film")
def _(c):
    c.fade("#b3246a", "#3a0f4a"); c.text("DANH MỤC", 0.12, 0.05, 0.88, 0.13, "#ffd98a", "cond"); c.text("BÀI HÁT", 0.08, 0.13, 0.92, 0.32, "#ffffff", "anton"); mic(c, 0.42, 0.52, 0.42, 30)
    note(c, 0.78, 0.48, 0.18, "#ffd98a", True); c.text("Tập 12", 0.6, 0.86, 0.92, 0.94, "#ffffff", "lobster"); c.text("NGÕ NHỎ", 0.08, 0.87, 0.5, 0.93, "#ffd98a", "cond")


@item("kidsnote", 240, 180, "#f4efda")
def _(c):
    for i in range(8):
        c.line([(0, 0.16 + i * 0.105), (1, 0.16 + i * 0.105)], "#b9c6d8", 0.8)
    c.line([(0.1, 0), (0.1, 1)], "#d89a9a", 0.8)
    c.text("Ba ơi, mẹ với con đi trước.\nCả nhà cô Hạnh cũng đi.\nBa về thì ra bến xe nha.\nCon để đèn cho ba đó.", 0.13, 0.06, 0.97, 0.66, "#28407a", "regular", align="left"); c.text("Bống", 0.6, 0.68, 0.85, 0.82, "#28407a", "lobster")
    star(c, 0.9, 0.8, 0.09, "#e0a52c"); star(c, 0.16, 0.84, 0.06, "#e0a52c"); c.hand(5, 7)


@item("kidsdraw", 240, 180, "#f7f3e6")
def _(c):
    c.rect(0, 0.78, 1, 1, "#6cb04a"); c.oval(0.88, 0.14, 0.13, 0.13, "#f2b92c"); [c.line([(0.88 + 0.12 * math.cos(a), 0.14 + 0.16 * math.sin(a)), (0.88 + 0.18 * math.cos(a), 0.14 + 0.24 * math.sin(a))], "#f2b92c", 2) for a in np.linspace(0, 6.28, 10)]
    for x, h, col in ((0.22, 0.52, "#2f62b8"), (0.42, 0.46, "#c9367a"), (0.59, 0.30, "#e08a2a")):
        y = 0.80 - h
        c.oval(x, y, 0.075 * h / 0.4, 0.075 * h / 0.4, "#f0c49a", "#3a2a20", 1.6); c.shape(x, y + 0.5 * h, h, [(-0.16, 0.42), (0.16, 0.42), (0.07, -0.30), (-0.07, -0.30)], col); c.oval(x - 0.015, y - 0.01, 0.01, 0.012, "#23201c"); c.oval(x + 0.015, y - 0.01, 0.01, 0.012, "#23201c")
        for f in (-1, 1):
            c.line([(x + f * 0.05 * h, y + 0.36 * h), (x + f * 0.17, y + 0.42 * h)], "#3a2a20", 1.8); c.line([(x + f * 0.03, y + 0.88 * h), (x + f * 0.035, 0.84)], "#3a2a20", 1.8)
    mic(c, 0.70, 0.60, 0.16, 20); note(c, 0.80, 0.42, 0.16, "#c9367a"); note(c, 0.10, 0.22, 0.14, "#2f62b8", True); c.text("nhà mình", 0.32, 0.05, 0.64, 0.17, "#c9367a", "lobster"); c.hand(9, 8)


@item("repair", 310, 214, "#f0e4b8")
def _(c):
    c.rect(0.02, 0.03, 0.98, 0.97, None, 0, "#c4211b", 4); c.text("PHÒNG ĐANG SỬA", 0.06, 0.08, 0.94, 0.42, "#c4211b", "anton"); c.text("XIN LỖI QUÝ KHÁCH", 0.12, 0.46, 0.88, 0.66, "#23242a"); c.text("Mai thợ tới dán lại nệm tường, mời quý khách phòng 5.", 0.08, 0.74, 0.92, 0.86, "#28407a", "regular"); c.hand(3, 4)


@item("banner_class", 900, 176, "#b01a1c", "cloth")
def _(c):
    c.fade("#c42223", "#8f1416"); c.rect(0.008, 0.045, 0.992, 0.955, None, 0, "#f2c84a", 2)
    c.text("HỌP LỚP 12A3", 0.05, 0.07, 0.95, 0.60, "#ffd84e", "anton"); c.text("MƯỜI LĂM NĂM NGÀY RA TRƯỜNG  -  THPT XÓM CẦU", 0.08, 0.66, 0.92, 0.88, "#fff4dd")
    for x in (0.05, 0.95):
        flower(c, x, 0.36, 0.5, "#f7b8cf", "#f2c84a", 9)


@item("banner_bday", 700, 148, "#d6377f", "cloth")
def _(c):
    c.fade("#ef5a9c", "#a52a78"); c.text("Mừng sinh nhật Bảo Châu", 0.05, 0.03, 0.80, 0.80, "#ffffff", "pacifico"); star(c, 0.905, 0.50, 0.43, "#ffd84e"); c.text("20", 0.86, 0.33, 0.95, 0.72, "#a52a78", "anton")
    rng = np.random.default_rng(12)
    for _ in range(70):
        x, y = rng.random(), rng.random(); c.oval(x, y, 0.018, 0.018, ("#ffd84e", "#8fe3ff", "#ffffff", "#ffb3d4")[rng.integers(4)])


@item("ledger", 300, 210, "#efe8cf")
def _(c):
    c.text("SỔ PHÒNG   tối thứ bảy 23/10", 0.05, 0.03, 0.95, 0.12, "#28407a", "cond", align="left")
    rows = ("P1  sinh nhật Bảo Châu, 20 khách, bánh gửi tủ lạnh", "P2  lớp 12A3, 4 két bia, hát tới 1 giờ", "P3  ĐÓNG - ống nước lại xì", "P4  VIP anh Tám, chưa trả tiền tuần trước", "P5  cô Hạnh, có 4 đứa nhỏ, cho mượn đồ chơi", "P6  đang sửa, đừng nhận khách", "P7  thêm 6 người, họ kêu khóa cửa lại??", "P8  thợ hàn còn làm, nhớ nhắc tắt máy", "22h40  ngoài hẻm la dữ quá, kéo cửa cuốn xuống")
    for i, s in enumerate(rows):
        y = 0.145 + i * 0.092
        c.line([(0.04, y + 0.082), (0.96, y + 0.082)], "#b9c6d8", 0.7); c.text(s, 0.05, y, 0.95, y + 0.076, "#a3241c" if i == 8 else "#28407a", "regular", align="left")
    c.hand(14, 3)


@item("licence", 270, 196, "#f5ecd0")
def _(c):
    c.rect(0.03, 0.04, 0.97, 0.96, None, 0, "#b3862e", 3); c.text("GIẤY CHỨNG NHẬN", 0.1, 0.09, 0.9, 0.25, "#a3241c"); c.text("ĐỦ ĐIỀU KIỆN KINH DOANH KARAOKE", 0.1, 0.27, 0.9, 0.36, "#23242a", "cond")
    c.text("Cấp cho quán: NGÕ NHỎ\nSố phòng: 08      Bình chữa cháy: 02\nLối thoát sau: có", 0.1, 0.42, 0.72, 0.72, "#23242a", "regular", align="left"); c.text("HẾT HẠN 30/9", 0.55, 0.76, 0.92, 0.9, "#c4211b", tilt=8); c.oval(0.8, 0.6, 0.13, 0.13, None, "#c4211b", 2)


@item("storechart", 200, 140, "#e9e2cd")
def _(c):
    c.text("KHO BIA - TUẦN NÀY", 0.05, 0.04, 0.95, 0.16, "#a3241c", "cond")
    for i, (a, b) in enumerate((("Bến Đò lon", "|||| |||| ||"), ("Bến Đò chai", "|||| ||||"), ("Nước ngọt", "|||| |"), ("Nước suối", "|||| |||| ||||"), ("Vỏ trả", "|||| ||"))):
        y = 0.22 + i * 0.15
        c.text(a, 0.05, y, 0.42, y + 0.11, "#23242a", "regular", align="left"); c.text(b, 0.46, y, 0.95, y + 0.11, "#28407a", "cond", align="left")


@item("stocknote", 150, 150, "#f0d968")
def _(c):
    c.text("Kho hết\nđá viên.\nAi đi mua\nkhóa cửa\nsau!", 0.08, 0.08, 0.92, 0.92, "#28407a", "regular", align="left"); c.hand(21, 5)


# --- plates --------------------------------------------------------------------------------------------------

ROOM_COLOUR = {1: ("#ff4fa3", "Phượng Hồng"), 2: ("#3f7dff", "Bạn Cũ"), 3: ("#22d6d0", "Biển Nhớ"), 4: ("#ffc447", "V.I.P"), 5: ("#8fe04a", "Gia Đình"), 6: ("#d9d4c8", "Mai Vàng"), 7: ("#ff4b3a", "Trăng Đỏ"), 8: ("#ff8a2a", "Lửa Tình")}
for _i, (_col, _n) in ROOM_COLOUR.items():
    def _plate(c, i=_i, col=_col, n=_n):
        c.fade("#2a2730", "#0f0d13"); c.rect(0.05, 0.04, 0.95, 0.96, None, 0.05, "#c99a42", 3); c.text(str(i), 0.2, 0.08, 0.8, 0.66, col, "bungee"); c.text(n, 0.1, 0.70, 0.9, 0.90, "#f1dcae", "lobster")
    item("room_%d" % _i, 140, 176, "#17151b", "film")(_plate)


def small_plate(name, s, w, h, base="#1f4a86", ink="#f3f1e6", face="bold"):
    @item(name, w, h, base, "film")
    def _(c):
        c.rect(0.02, 0.05, 0.98, 0.95, None, 0.1, ink, 1.6); c.text(s, 0.07, 0.14, 0.93, 0.86, ink, face)


small_plate("staff", "NHÂN VIÊN", 210, 66); small_plate("kitchen", "BẾP", 120, 66, "#7a2a1c"); small_plate("store", "KHO", 120, 66, "#7a2a1c"); small_plate("wc", "TOILET", 150, 66, "#1c6a62")
small_plate("owner", "PHÒNG CHỦ QUÁN", 230, 60, "#3a3340", "#f1dcae"); small_plate("camera", "CÓ CAMERA 24/24", 210, 60, "#d8b02a", "#1b1b1b", "cond"); small_plate("shut", "TẠM ĐÓNG", 170, 66, "#a3241c", "#fff2d8")


@item("nosmoke", 116, 116, "#f3f1e6", "film")
def _(c):
    c.rect(0.24, 0.47, 0.70, 0.55, "#23242a"); c.rect(0.72, 0.47, 0.78, 0.55, "#c4211b"); c.line([(0.75, 0.42), (0.73, 0.34), (0.78, 0.28)], "#6a6d70", 1.6); c.oval(0.5, 0.5, 0.42, 0.42, None, "#c4211b", 9); c.line([(0.21, 0.21), (0.79, 0.79)], "#c4211b", 9)


# --- faces of the machines -----------------------------------------------------------------------------------

@item("grille", 232, 232, "#101013", "metal")
def _(c):
    n = 34
    for j in range(n):
        for i in range(n + 1):
            c.oval((i + 0.5 * (j % 2)) / n, (j + 0.5) / n, 0.0115, 0.0115, "#000000")
            c.d.arc(((i + 0.5 * (j % 2)) / n * c.w - 6, (j + 0.5) / n * c.h - 6, (i + 0.5 * (j % 2)) / n * c.w + 6, (j + 0.5) / n * c.h + 6), 20, 160, fill=(64, 64, 72), width=1)


@item("cone", 180, 180, "#121214", "card")
def _(c):
    for r, col in ((0.49, "#2a2a2e"), (0.45, "#17171a"), (0.42, "#333337"), (0.36, "#1d1d20"), (0.33, "#232327"), (0.14, "#2e2e33"), (0.12, "#1a1a1d")):
        c.oval(0.5, 0.5, r, r, col)
    for k in range(48):
        a = k * math.pi / 24; c.line([(0.5 + 0.15 * math.cos(a), 0.5 + 0.15 * math.sin(a)), (0.5 + 0.32 * math.cos(a), 0.5 + 0.32 * math.sin(a))], "#29292d", 0.7)


@item("brand", 150, 40, "#101013", "metal")
def _(c):
    c.text("NGÂN VANG", 0.04, 0.12, 0.96, 0.9, "#d9d4c8", "bungee")


def knob(c, x, y, r, a, col="#c9ccd2"):
    c.oval(x, y, r * 1.25, r * 1.25, "#08080a"); c.oval(x, y, r, r, "#2a2a30", "#55555c", 1); k = c.h / c.w; c.line([(x, y), (x + r * k * 0.9 * math.sin(a), y - r * 0.9 * math.cos(a))], col, 1.6)


@item("amp", 400, 122, "#17171b", "metal")
def _(c):
    rng = np.random.default_rng(31)
    c.rect(0.01, 0.04, 0.99, 0.96, None, 0.03, "#3a3a42", 1.5); c.text("NGÂN VANG", 0.03, 0.10, 0.18, 0.28, "#e9b83a", "bungee"); c.text("KA-900  MIXING AMPLIFIER", 0.03, 0.30, 0.22, 0.42, "#9a9aa4", "cond")
    for i, x in enumerate(np.linspace(0.28, 0.80, 9)):
        for y in (0.28, 0.66):
            knob(c, x, y, 0.10, rng.uniform(-2.2, 2.2))
        c.text(("MIC 1", "MIC 2", "HI", "MID", "LOW", "ECHO", "DELAY", "REPEAT", "BAL")[i], x - 0.028, 0.84, x + 0.028, 0.94, "#c9ccd2", "cond")
    knob(c, 0.905, 0.46, 0.27, 0.9, "#e9b83a"); c.text("VOLUME", 0.86, 0.84, 0.95, 0.94, "#c9ccd2", "cond")
    for x in (0.05, 0.10, 0.15):
        c.oval(x, 0.68, 0.075, 0.075, "#050506", "#7a7a84", 2)


@item("mixer", 380, 270, "#1a1c22", "metal")
def _(c):
    rng = np.random.default_rng(32); n = 10
    for i in range(n):
        x = 0.05 + i * 0.086
        c.line([(x + 0.043, 0.03), (x + 0.043, 0.97)], "#2f323b", 1)
        for j, col in enumerate(("#c9ccd2", "#58a6e8", "#58a6e8", "#58c98a", "#e9b83a")):
            knob(c, x, 0.10 + j * 0.085, 0.026, rng.uniform(-2, 2), col)
        c.oval(x, 0.53, 0.014, 0.014, "#c4211b" if rng.random() < 0.5 else "#3a1512"); c.rect(x - 0.004, 0.58, x + 0.004, 0.93, "#000000"); y = rng.uniform(0.62, 0.88); c.rect(x - 0.017, y - 0.028, x + 0.017, y + 0.028, "#c9ccd2" if i < 8 else "#c4211b", 0.01); c.line([(x - 0.017, y), (x + 0.017, y)], "#1a1c22", 1)
    c.text("NGÂN VANG", 0.90, 0.05, 0.99, 0.12, "#e9b83a", "cond")
    for k in range(12):
        c.rect(0.925, 0.60 - k * 0.03, 0.945, 0.62 - k * 0.03, "#c4211b" if k > 9 else "#e9b83a" if k > 7 else "#2d8a4a"); c.rect(0.955, 0.60 - k * 0.03, 0.975, 0.62 - k * 0.03, "#c4211b" if k > 9 else "#e9b83a" if k > 7 else "#2d8a4a")
    c.rect(0.925, 0.70, 0.975, 0.93, "#000000"); c.rect(0.922, 0.78, 0.978, 0.83, "#e9b83a", 0.01)


@item("player", 390, 84, "#141418", "metal")
def _(c):
    c.rect(0.01, 0.06, 0.99, 0.94, None, 0.04, "#3a3a42", 1.5); c.rect(0.05, 0.22, 0.30, 0.42, "#050506"); c.text("MÁY HÁT 50.000 BÀI", 0.05, 0.55, 0.30, 0.80, "#9a9aa4", "cond"); c.rect(0.36, 0.2, 0.66, 0.78, "#04110a"); c.text("50190", 0.42, 0.24, 0.60, 0.74, "#3ad77a", "bold")
    for i in range(6):
        c.rect(0.71 + i * 0.045, 0.35, 0.74 + i * 0.045, 0.62, "#3a3a42", 0.05)


@item("remote", 60, 176, "#1d1d22", "film")
def _(c):
    c.rect(0.25, 0.03, 0.75, 0.06, "#4a0f12"); cols = ("#c4211b", "#3a3a42", "#3a3a42", "#2f62b8")
    for j in range(9):
        for i in range(3):
            c.rect(0.12 + i * 0.27, 0.10 + j * 0.085, 0.32 + i * 0.27, 0.155 + j * 0.085, "#c4211b" if (i, j) == (0, 0) else "#2d8a4a" if (i, j) == (2, 0) else "#e9b83a" if j == 1 and i == 1 else "#8b8b95" if j > 4 else "#44444d", 0.012)
    c.text("NGÂN VANG", 0.15, 0.91, 0.85, 0.95, "#9a9aa4", "cond")


@item("kiosk", 210, 270, "#1c1826", "film")
def _(c):
    c.fade("#3a2458", "#141018"); c.rect(0.06, 0.04, 0.94, 0.50, "#040406", 0.02, "#6a6a78", 2); c.text("CHỌN BÀI", 0.2, 0.52, 0.8, 0.59, "#ffd98a", "bungee")
    for j in range(4):
        for i in range(3):
            c.rect(0.12 + i * 0.17, 0.62 + j * 0.085, 0.26 + i * 0.17, 0.685 + j * 0.085, "#d9d4c8", 0.02); c.text("123456789*0#"[j * 3 + i], 0.13 + i * 0.17, 0.625 + j * 0.085, 0.25 + i * 0.17, 0.68 + j * 0.085, "#23242a")
    for j, (s, col) in enumerate((("HÁT", "#2d8a4a"), ("DỪNG", "#c4211b"), ("ƯU TIÊN", "#d07a1c"), ("GỌI", "#2f62b8"))):
        c.rect(0.66, 0.62 + j * 0.085, 0.92, 0.685 + j * 0.085, col, 0.02); c.text(s, 0.68, 0.625 + j * 0.085, 0.90, 0.68 + j * 0.085, "#ffffff")


@item("vending", 210, 330, "#8f1c24", "film")
def _(c):
    c.fade("#b3262e", "#5c1016"); c.text("BIA BẾN ĐÒ", 0.05, 0.02, 0.95, 0.12, "#ffe9a8", "anton"); c.text("Lạnh teo!", 0.2, 0.88, 0.8, 0.97, "#ffffff", "lobster"); beer(c, 0.5, 0.50, 0.66)


# --- things to eat and drink ----------------------------------------------------------------------------------

@item("can", 190, 112, "#d5cdb5", "metal")
def _(c):
    c.fade("#e9e2cc", "#c9bd9c"); c.rect(0, 0.0, 1, 0.12, "#244a7a"); c.rect(0, 0.88, 1, 1, "#244a7a")
    for x in (0.25, 0.75):
        c.text("BIA", x - 0.12, 0.17, x + 0.12, 0.32, "#a3241c", "cond"); c.text("BẾN ĐÒ", x - 0.2, 0.31, x + 0.2, 0.56, "#244a7a", "anton"); c.shape(x, 0.72, 0.2, [(-0.9, 0), (0.9, -0.05), (0.6, 0.45), (-0.55, 0.48)], "#c2951f")


@item("bottle", 150, 96, "#e8dfc2")
def _(c):
    c.rect(0, 0, 1, 0.16, "#a3241c"); c.rect(0, 0.84, 1, 1, "#a3241c"); c.text("BẾN ĐÒ", 0.12, 0.2, 0.88, 0.62, "#244a7a", "anton"); c.text("BIA CHAI 450 ml", 0.2, 0.64, 0.8, 0.80, "#23242a", "cond")


@item("beercase", 270, 180, "#a8844f", "card")
def _(c):
    c.rect(0.03, 0.08, 0.97, 0.92, "#244a7a"); c.text("BIA", 0.36, 0.11, 0.64, 0.27, "#ffe9a8", "cond"); c.text("BẾN ĐÒ", 0.08, 0.27, 0.92, 0.70, "#ffffff", "anton"); c.text("24 LON x 330 ml", 0.22, 0.74, 0.78, 0.87, "#ffe9a8", "cond")


@item("cakeside", 160, 80, "#f3e6da", "film")
def _(c):
    c.fade("#fbf1e8", "#ecd6cb")
    for i in range(9):
        x = (i + 0.5) / 9; c.oval(x, 0.10, 0.17, 0.17, "#ff8fb8"); c.oval(x, 0.90, 0.12, 0.10, "#ffd9e6")
    c.text("Bảo Châu", 0.22, 0.28, 0.78, 0.76, "#c9367a", "pacifico")


@item("caketop", 140, 140, "#fbf1e8", "film")
def _(c):
    c.oval(0.5, 0.5, 0.5, 0.5, "#fbf1e8")
    for i in range(14):
        a = i * 2 * math.pi / 14; c.oval(0.5 + 0.42 * math.cos(a), 0.5 + 0.42 * math.sin(a), 0.055, 0.055, "#ff8fb8")
    c.text("20", 0.28, 0.3, 0.72, 0.72, "#c9367a", "anton")
    for i in range(5):
        a = i * 2 * math.pi / 5 + 0.3; c.oval(0.5 + 0.30 * math.cos(a), 0.5 + 0.30 * math.sin(a), 0.05, 0.055, "#d2301f")


@item("tissue", 120, 70, "#e6f1f3", "film")
def _(c):
    c.fade("#eaf7fa", "#a8d3df"); c.text("KHĂN GIẤY", 0.08, 0.12, 0.92, 0.5, "#1f5a86"); flower(c, 0.2, 0.75, 0.3, "#ff9ec2", "#ffd84e", 8); c.text("mềm, thơm", 0.36, 0.60, 0.92, 0.86, "#c9367a", "lobster")


@item("snack", 120, 150, "#d87a1c", "film")
def _(c):
    c.fade("#f0a02a", "#c4471c"); c.text("KHÔ GÀ", 0.06, 0.12, 0.94, 0.36, "#fff3dc", "anton"); c.text("LÁ CHANH", 0.1, 0.38, 0.9, 0.5, "#4a6a1c"); [leaf(c, 0.3 + 0.2 * i, 0.72, 0.3, -1.2 + 0.4 * i, "#5a8a2a") for i in range(3)]; T.crimp(c, "#c4471c", 0.05)


@item("balls", 128, 128, "#d8d2c6", "film")
def _(c):
    pass


# --- light boxes and displays: the same print is also the light -------------------------------------------------

@item("g_exit", 250, 100, "#0a5a2c", "glow")
def _(c):
    c.fade("#12a352", "#0b7a3c"); c.text("LỐI THOÁT", 0.41, 0.2, 0.96, 0.8, "#ffffff")
    c.oval(0.165, 0.2, 0.08, 0.08, "#ffffff")
    c.line([(0.155, 0.32), (0.14, 0.58), (0.19, 0.72), (0.175, 0.9)], "#ffffff", 5); c.line([(0.14, 0.58), (0.10, 0.74), (0.055, 0.76)], "#ffffff", 5); c.line([(0.155, 0.36), (0.205, 0.5), (0.24, 0.44)], "#ffffff", 3.6); c.line([(0.155, 0.36), (0.105, 0.42), (0.10, 0.55)], "#ffffff", 3.6)
    c.shape(0.30, 0.5, 0.17, [(-0.8, -0.35), (0, -0.35), (0, -0.9), (1, 0), (0, 0.9), (0, 0.35), (-0.8, 0.35)], "#ffffff")


@item("g_vip", 250, 100, "#1c1206", "glow")
def _(c):
    c.fade("#2a1a08", "#120a04"); glowing(c, lambda q: (q.text("V.I.P", 0.2, 0.08, 0.8, 0.92, "#ffcf5a", "bungee"), star(q, 0.1, 0.5, 0.24, "#ffcf5a"), star(q, 0.9, 0.5, 0.24, "#ffcf5a")), 6)


@item("g_menu", 440, 270, "#2a0f3a", "glow")
def _(c):
    c.fade("#5a1a7a", "#1c0a34"); c.text("Mời dùng thử", 0.05, 0.05, 0.55, 0.26, "#ffb3d4", "pacifico"); fruit(c, 0.24, 0.60, 0.44); c.text("Trái cây dĩa", 0.08, 0.84, 0.40, 0.95, "#ffffff", "lobster")
    for i, x in enumerate((0.56, 0.645, 0.73)):
        beer(c, x, 0.56, 0.62)
    c.text("BIA BẾN ĐÒ", 0.50, 0.86, 0.80, 0.95, "#ffd84e", "anton"); c.oval(0.89, 0.24, 0.17, 0.17, "#ffd84e"); c.text("15K", 0.83, 0.14, 0.95, 0.34, "#a3241c", "anton"); c.text("HAPPY\nHOUR\n14h-17h", 0.83, 0.48, 0.96, 0.80, "#8fe3ff", "cond")


@item("g_price", 280, 390, "#200a3a", "glow")
def _(c):
    c.fade("#4a1470", "#140626"); c.text("Ngõ Nhỏ", 0.08, 0.02, 0.92, 0.17, "#ff9ecb", "pacifico"); c.rect(0.06, 0.185, 0.94, 0.29, "#e8327e", 0.02); c.text("KARAOKE GIA ĐÌNH", 0.09, 0.195, 0.91, 0.28, "#ffffff")
    for i, s in enumerate(("8 PHÒNG LẠNH", "ÂM THANH SỐNG ĐỘNG", "50.000 BÀI HÁT", "CÓ PHÒNG V.I.P")):
        star(c, 0.13, 0.36 + i * 0.075, 0.022, "#ffd84e"); c.text(s, 0.20, 0.33 + i * 0.075, 0.94, 0.39 + i * 0.075, "#e9dcff", "cond", align="left")
    c.rect(0.06, 0.64, 0.94, 0.86, "#ffd84e", 0.03); c.text("80.000đ", 0.08, 0.65, 0.66, 0.85, "#a3241c", "anton"); c.text("MỘT\nGIỜ", 0.70, 0.67, 0.91, 0.83, "#2a0f3a"); c.text("MỞ CỬA 10h - 24h", 0.1, 0.885, 0.9, 0.965, "#8fe3ff")


@item("g_open", 200, 96, "#10040a", "glow")
def _(c):
    c.fade("#1c0812", "#0a0306"); glowing(c, lambda q: q.text("MỞ CỬA", 0.08, 0.12, 0.92, 0.88, "#ff3b4e", "bungee"), 6); c.rect(0.03, 0.06, 0.97, 0.94, None, 0.12, "#3fc6ff", 3)


def dots(name, w, h, s, face="cond"):
    @item(name, w, h, "#050304", "glow")
    def _(c):
        """A board of red diodes, one diode every 4 px."""
        n = int(h / 4); m = int(w / 4); size = n
        big = Image.new("L", (m * 4, n * 4)); d = ImageDraw.Draw(big)
        while True:
            f = ImageFont.truetype(os.path.join(T.FONTS, T.FILES[face]), size * 4); b = d.textbbox((0, 0), s, font=f)
            if b[2] - b[0] < m * 3.9 and b[3] - b[1] < n * 3.9:
                break
            size -= 1
        d.text(((m * 4 - b[2] - b[0]) / 2, (n * 4 - b[3] - b[1]) / 2), s, font=f, fill=255); a = np.asarray(big.resize((m, n), Image.BOX))
        for j in range(n):
            for i in range(m):
                on = a[j, i] > 110; c.oval((i + 0.5) / m, (j + 0.5) / n, 1.6 / h, 1.6 / h, ("#ff5a2a" if (i // 40) % 2 else "#ff2a22") if on else "#24090a")


dots("g_led", 860, 96, "KARAOKE NGÕ NHỎ * PHÒNG LẠNH * ÂM THANH HAY"); dots("g_led2", 420, 96, "KÍNH CHÀO QUÝ KHÁCH")


@item("g_pos", 230, 164, "#0c1c3a", "glow")
def _(c):
    c.rect(0, 0, 1, 0.12, "#2f62b8"); c.text("NGÕ NHỎ - TÍNH GIỜ PHÒNG", 0.03, 0.015, 0.7, 0.105, "#ffffff", "cond", align="left"); c.text("23:07", 0.82, 0.015, 0.97, 0.105, "#ffffff", "cond")
    for i in range(8):
        x, y = 0.03 + (i % 4) * 0.24, 0.17 + (i // 4) * 0.36; busy = i + 1 in (1, 2, 4, 5, 7)
        c.rect(x, y, x + 0.22, y + 0.31, "#a3241c" if busy else "#5a6472" if i + 1 in (3, 6) else "#d07a1c", 0.02); c.text("P%d" % (i + 1), x + 0.02, y + 0.02, x + 0.12, y + 0.13, "#ffffff"); c.text({3: "ĐÓNG", 6: "ĐANG SỬA", 8: "THỢ HÀN"}.get(i + 1, "04:%02d:12" % (7 + i * 6)), x + 0.02, y + 0.17, x + 0.20, y + 0.27, "#ffe9a8", "cond")
    c.text("Chưa thanh toán: 5 phòng", 0.04, 0.90, 0.6, 0.98, "#ff9a8a", "regular", align="left")


@item("g_cctv", 230, 164, "#0a0c0c", "glow")
def _(c):
    rng = np.random.default_rng(41)
    for i, s in enumerate(("CAM1 CỬA TRƯỚC", "CAM2 HÀNH LANG", "CAM3 KHO", "MẤT TÍN HIỆU")):
        x, y = 0.02 + (i % 2) * 0.49, 0.02 + (i // 2) * 0.49
        c.rect(x, y, x + 0.47, y + 0.47, "#1c2422")
        if i == 0:
            c.poly([(x, y + 0.47), (x + 0.16, y + 0.2), (x + 0.31, y + 0.2), (x + 0.47, y + 0.47)], "#59685f"); [c.shape(x + u, y + v, 0.12, [(-0.18, 0.9), (0.18, 0.9), (0.24, -0.2), (0.1, -0.9), (-0.1, -0.9), (-0.24, -0.2)], "#0c100f") for u, v in ((0.18, 0.27), (0.27, 0.24), (0.34, 0.30))]
        elif i == 1:
            c.poly([(x, y + 0.47), (x + 0.19, y + 0.22), (x + 0.28, y + 0.22), (x + 0.47, y + 0.47)], "#4a5a52"); c.poly([(x + 0.19, y + 0.09), (x + 0.28, y + 0.09), (x + 0.28, y + 0.22), (x + 0.19, y + 0.22)], "#8fa89a"); c.shape(x + 0.235, y + 0.20, 0.08, [(-0.2, 0.9), (0.2, 0.9), (0.24, -0.2), (0.1, -0.9), (-0.1, -0.9), (-0.24, -0.2)], "#0c100f")
        elif i == 2:
            [c.rect(x + 0.04 + 0.1 * k, y + 0.16, x + 0.12 + 0.1 * k, y + 0.40, "#3f4d46") for k in range(4)]
        for _ in range(60 if i < 3 else 700):
            u, v = rng.random() * 0.46, rng.random() * 0.46; c.rect(x + u, y + v, x + u + 0.012, y + v + 0.004, "#a8bab0" if i == 3 else "#3a4742")
        c.text(s, x + 0.02, y + 0.40, x + 0.36, y + 0.455, "#d8f3e4", "cond", align="left")


@item("g_vu", 150, 40, "#030806", "glow")
def _(c):
    for j in range(2):
        n = (13, 10)[j]
        for i in range(18):
            c.rect(0.02 + i * 0.054, 0.12 + j * 0.44, 0.058 + i * 0.054, 0.44 + j * 0.44, ("#ff3b2a" if i > 14 else "#ffc22a" if i > 11 else "#2ae06a") if i < n else "#0c2015")


@item("g_buttons", 150, 40, "#0c0a10", "glow")
def _(c):
    for i, col in enumerate(("#ff3b4e", "#ffc22a", "#2ae06a", "#3fa6ff", "#d05aff")):
        c.oval(0.1 + i * 0.2, 0.5, 0.34, 0.34, col); c.oval(0.1 + i * 0.2 - 0.02, 0.4, 0.1, 0.08, "#ffffff")


@item("g_tank", 380, 230, "#062a5a", "glow")
def _(c):
    c.fade("#1f8ae0", "#062a5a"); rng = np.random.default_rng(43)
    for i in range(16):
        x = rng.random(); c.poly([(x, 0), (x + 0.03, 0), (x + 0.03 + rng.uniform(-0.1, 0.1), 0.8), (x - 0.04, 0.8)], "#2f9aea")
    c.im = c.im.filter(ImageFilter.GaussianBlur(5 * Q)); c.d = ImageDraw.Draw(c.im)
    for i in range(26):
        x = rng.random(); h = rng.uniform(0.15, 0.5); col = ("#1c6a3a", "#2a8a4a", "#7a2a5a", "#b8562a")[rng.integers(4)]
        for k in range(4):
            leaf(c, x, 1.0, h, -math.pi / 2 + rng.uniform(-0.4, 0.4), col)
    for i in range(8):
        T.fish(c, rng.uniform(0.08, 0.92), rng.uniform(0.15, 0.65), rng.uniform(0.10, 0.18), ("#ff8a2a", "#ffd84e", "#ff4b3a", "#e9f3ff")[rng.integers(4)], (-1, 1)[rng.integers(2)])
    T.bubbles(c, 4, 30, "#bfe4ff", (0.1, 0.1, 0.9, 0.8)); c.rect(0, 0.93, 1, 1, "#8c7a52")


def poster(name, back, title, sub, foot, ink="#ffffff", glow="#ff4fa3", face="pacifico"):
    @item(name, 250, 350, "#10061c", "glow")
    def _(c):
        photo(c, back, dark=0.78, sat=1.35)
        a = np.asarray(c.im, np.float32); y = np.linspace(0, 1, c.h)[:, None, None]; tone = np.array(rgb(glow), np.float32) * 0.55
        shade = np.clip(np.abs(y - 0.45) * 2.2 - 0.25, 0, 0.92); c.im = Image.fromarray((a * (1 - shade) + tone * shade * 0.6).astype(np.uint8)); c.d = ImageDraw.Draw(c.im)
        glowing(c, lambda q: q.text(title, 0.06, 0.04, 0.94, 0.30, ink, face), 5, 0.6); c.text(sub, 0.08, 0.74, 0.92, 0.86, "#ffe9a8", "anton"); c.text(foot, 0.08, 0.885, 0.92, 0.945, "#ffffff", "cond"); c.rect(0.025, 0.018, 0.975, 0.982, None, 0.02, "#ffffff", 1.6)


poster("g_poster_1", "tv-ha-long", "Đêm nhạc\nBến Sông", "TỐI THỨ BẢY 23/10", "Hát mộc, không thu vé - quán Ngõ Nhỏ")
poster("g_poster_2", "tv-lotus", "Giọng ca\nvàng khu phố", "GIẢI NHẤT: 10 KÉT BIA", "Ghi tên ở quầy trước ngày 30", glow="#a04bff")
poster("g_poster_3", "tv-terraces", "Hát 2 giờ\ntặng trái cây", "TỪ THỨ HAI TỚI THỨ NĂM", "Áp dụng cho mọi phòng, trừ V.I.P", glow="#2a9aff")


# --- cut-outs --------------------------------------------------------------------------------------------------

@item("c_bunting", 800, 104, "#d6377f", "cut")
def _(c):
    s = "SINH NHẬT VUI VẺ"; n = 17; cols = ("#ff4f8f", "#ffc22a", "#3fc6ff", "#8fe04a", "#d05aff")
    sag = lambda t: 0.05 + 0.22 * 4 * t * (1 - t) * 0.6
    c.line([(t, sag(t)) for t in np.linspace(0, 1, 40)], "#e9e2cf", 2.4)
    for i in range(n):
        if i in (5, 13):
            continue                                                       # torn off
        t = (i + 0.5) / n; w = 0.4 / n
        c.poly([(t - w, sag(t - w)), (t + w, sag(t + w)), (t, sag(t) + 0.72)], cols[i % 5])
        if i < len(s) and s[i] != " ":
            c.text(s[i], t - w * 0.62, sag(t) + 0.02, t + w * 0.62, sag(t) + 0.42, "#ffffff", "anton")


@item("c_tinsel", 300, 380, "#d8a94a", "cut")
def _(c):
    rng = np.random.default_rng(51); n = 46
    c.rect(0, 0, 1, 0.03, "#b8862e")
    for i in range(n):
        x = (i + 0.5) / n; L = rng.uniform(0.55, 1.0) if rng.random() > 0.12 else rng.uniform(0.1, 0.4); drift = rng.uniform(-0.02, 0.02)
        for k in range(24):
            t0, t1 = k / 24 * L, (k + 1) / 24 * L; v = 0.5 + 0.5 * math.sin(k * 1.3 + i * 2.1 + rng.random())
            c.poly([(x + drift * t0 - 0.0085, t0), (x + drift * t0 + 0.0085, t0), (x + drift * t1 + 0.0085, t1), (x + drift * t1 - 0.0085, t1)], "#%02x%02x%02x" % mix((190, 130, 40), (255, 236, 170), v))


@item("c_web", 200, 200, "#c9c6ba", "cut")
def _(c):
    rng = np.random.default_rng(52); ang = np.linspace(0.02, math.pi / 2 - 0.02, 8)
    for a in ang:
        c.line([(0, 0), (0.98 * math.cos(a), 0.98 * math.sin(a))], "#c9c6ba", 0.8)
    for r in np.linspace(0.14, 0.92, 11):
        pts = []
        for a, b in zip(ang, ang[1:]):
            for t in np.linspace(0, 1, 6):
                q = a + (b - a) * t; k = r * (1 - 0.10 * math.sin(math.pi * t)); pts.append((k * math.cos(q), k * math.sin(q)))
        c.line(pts, "#b9b6aa", 0.7)


@item("c_ribbon", 96, 260, "#ff4f8f", "cut")
def _(c):
    for k, (x, col) in enumerate(((0.25, "#ff4f8f"), (0.55, "#ffc22a"), (0.8, "#3fc6ff"))):
        pts = [(x + 0.13 * math.sin(t * 13 + k), t * (0.97 - 0.13 * k)) for t in np.linspace(0, 1, 60)]
        for i, (a, b) in enumerate(zip(pts, pts[1:])):
            c.line([a, b], "#%02x%02x%02x" % mix(rgb(col), (255, 255, 255), 0.5 + 0.5 * math.sin(i * 0.65) if i % 9 < 4 else 0), 6)


@item("c_tally", 330, 240, "#d8d2c0", "cut")
def _(c):
    rng = np.random.default_rng(53)
    for d in range(3):
        for g in range(3 if d < 2 else 1):
            x, y = 0.05 + g * 0.17, 0.08 + d * 0.22
            for i in range(5 if (d, g) != (2, 0) else 3):
                if i < 4:
                    c.line([(x + i * 0.027 + rng.uniform(-.003, .003), y + rng.uniform(0, .01)), (x + i * 0.027 + rng.uniform(-.006, .006), y + 0.15)], "#d8d2c0", 2.6)
                else:
                    c.line([(x - 0.016, y + 0.13), (x + 0.10, y + 0.03)], "#d8d2c0", 2.6)
    c.text("ngày thứ 23", 0.56, 0.08, 0.97, 0.26, "#d8d2c0", "regular"); c.text("còn 3 người\nhết nước\nnghe tiếng xe\nngoài bến", 0.54, 0.32, 0.97, 0.88, "#d8d2c0", "regular", align="left"); c.text("đừng hát nữa", 0.05, 0.76, 0.48, 0.94, "#d8d2c0", "regular"); c.hand(6, 6)


@item("c_warning", 340, 170, "#b01a1c", "cut")
def _(c):
    c.text("ĐỪNG MỞ", 0.03, 0.02, 0.97, 0.56, "#b01a1c", "anton"); c.text("NÓ NGHE ĐƯỢC", 0.10, 0.68, 0.94, 0.94, "#b01a1c", "bold"); rng = np.random.default_rng(54)
    for x in rng.uniform(0.06, 0.92, 9):
        y = rng.uniform(0.42, 0.54); c.line([(x, y), (x + 0.002, y + rng.uniform(0.08, 0.24))], "#b01a1c", rng.uniform(1.5, 3))
    c.hand(8, 9)


@item("c_sun", 150, 150, "#ffcf3a", "cut")
def _(c):
    for i in range(12):
        a = i * math.pi / 6; c.shape(0.5, 0.5, 0.5, [(0.98 * math.cos(a), 0.98 * math.sin(a)), (0.66 * math.cos(a + 0.2), 0.66 * math.sin(a + 0.2)), (0.66 * math.cos(a - 0.2), 0.66 * math.sin(a - 0.2))], "#ff9a2a")
    c.oval(0.5, 0.5, 0.33, 0.33, "#ffcf3a"); c.oval(0.40, 0.45, 0.03, 0.045, "#4a2a10"); c.oval(0.60, 0.45, 0.03, 0.045, "#4a2a10"); c.d.arc((0.36 * c.w, 0.38 * c.h, 0.64 * c.w, 0.68 * c.h), 20, 160, fill=rgb("#4a2a10"), width=5); c.oval(0.32, 0.56, 0.04, 0.03, "#ff8a6a"); c.oval(0.68, 0.56, 0.04, 0.03, "#ff8a6a")


@item("c_cloud", 190, 110, "#ffffff", "cut")
def _(c):
    for x, y, r in ((0.2, 0.64, 0.26), (0.38, 0.42, 0.36), (0.6, 0.38, 0.34), (0.78, 0.6, 0.28), (0.5, 0.68, 0.28)):
        c.oval(x, y, r * 1.05, r, "#ffffff")
    c.rect(0.12, 0.62, 0.9, 0.92, "#ffffff", 0.14); c.oval(0.4, 0.56, 0.045, 0.06, "#3a5a8a"); c.oval(0.58, 0.56, 0.045, 0.06, "#3a5a8a"); c.d.arc((0.42 * c.w, 0.5 * c.h, 0.56 * c.w, 0.80 * c.h), 20, 160, fill=rgb("#3a5a8a"), width=4)


@item("c_rainbow", 380, 200, "#ff4f6a", "cut")
def _(c):
    for i, col in enumerate(("#ff4f5a", "#ff9a2a", "#ffd83a", "#6fd04a", "#3fa6ff", "#a05aff")):
        r = 0.94 - i * 0.085; c.d.pieslice((0.5 * c.w - r * c.h, (0.98 - r) * c.h, 0.5 * c.w + r * c.h, (0.98 + r) * c.h), 180, 360, fill=rgb(col))
    a = np.array(c.im); yy, xx = np.mgrid[0:c.h, 0:c.w]; a[np.hypot(xx - 0.5 * c.w, yy - 0.98 * c.h) < 0.42 * c.h, 3] = 0; a[yy > 0.98 * c.h, 3] = 0; c.im = Image.fromarray(a); c.d = ImageDraw.Draw(c.im)
    for x in (0.1, 0.9):
        for dx, dy, r in ((-0.05, 0.86, 0.1), (0, 0.80, 0.13), (0.05, 0.87, 0.1)):
            c.oval(x + dx, dy, r * 1.15, r, "#ffffff")


@item("c_bear", 210, 250, "#b87a4a", "cut")
def _(c):
    for x in (0.28, 0.72):
        c.oval(x, 0.14, 0.095, 0.095, "#9a6236"); c.oval(x, 0.145, 0.055, 0.055, "#f0c9a0")
    c.oval(0.5, 0.72, 0.26, 0.26, "#b87a4a"); c.oval(0.5, 0.75, 0.17, 0.18, "#f0d2ac"); c.oval(0.5, 0.29, 0.25, 0.22, "#b87a4a"); c.oval(0.5, 0.37, 0.11, 0.08, "#f0d2ac"); c.oval(0.5, 0.335, 0.03, 0.022, "#2a1810")
    for x in (0.38, 0.62):
        c.oval(x, 0.26, 0.022, 0.028, "#2a1810"); c.oval(x, 0.95, 0.10, 0.05, "#9a6236")
    c.d.pieslice((0.42 * c.w, 0.36 * c.h, 0.58 * c.w, 0.45 * c.h), 0, 180, fill=rgb("#8a2a2a")); c.line([(0.24, 0.62), (0.34, 0.50), (0.44, 0.47)], "#9a6236", 17); c.line([(0.78, 0.60), (0.90, 0.46)], "#9a6236", 17); mic(c, 0.45, 0.43, 0.22, -30); note(c, 0.90, 0.16, 0.16, "#ff4f8f", True)


@item("c_rabbit", 180, 250, "#f7f3ee", "cut")
def _(c):
    for f in (-1, 1):
        c.d.ellipse(((0.5 + f * 0.17 - 0.085) * c.w, 0.0 * c.h, (0.5 + f * 0.17 + 0.085) * c.w, 0.32 * c.h), fill=rgb("#f7f3ee")); c.d.ellipse(((0.5 + f * 0.17 - 0.04) * c.w, 0.04 * c.h, (0.5 + f * 0.17 + 0.04) * c.w, 0.28 * c.h), fill=rgb("#ffb3c8"))
    c.oval(0.5, 0.74, 0.22, 0.24, "#ff8fb8"); c.oval(0.5, 0.40, 0.19, 0.16, "#f7f3ee")
    for x in (0.38, 0.62):
        c.oval(x, 0.38, 0.018, 0.026, "#2a1810"); c.oval(x + (0.09 if x > 0.5 else -0.09), 0.44, 0.022, 0.015, "#ffb3c8"); c.oval(x, 0.965, 0.07, 0.035, "#f7f3ee")
    c.oval(0.5, 0.425, 0.014, 0.01, "#ff6a8a"); c.d.arc((0.42 * c.w, 0.40 * c.h, 0.58 * c.w, 0.47 * c.h), 20, 160, fill=rgb("#8a4a4a"), width=4); c.line([(0.25, 0.68), (0.10, 0.56)], "#f7f3ee", 13); c.line([(0.75, 0.68), (0.90, 0.58)], "#f7f3ee", 13); note(c, 0.10, 0.44, 0.14, "#3fa6ff")


@item("c_star", 90, 90, "#ffd84e", "cut")
def _(c):
    star(c, 0.5, 0.52, 0.47, "#ffd84e", inner=0.5); c.oval(0.42, 0.5, 0.025, 0.04, "#6a4a10"); c.oval(0.58, 0.5, 0.025, 0.04, "#6a4a10")


@item("c_notes", 130, 130, "#ff4fa3", "cut")
def _(c):
    note(c, 0.32, 0.52, 0.8, "#ff4fa3", True); note(c, 0.78, 0.5, 0.6, "#3fa6ff")


for _n, _c in (("p_white", "#d8d5cc"), ("p_black", "#141417"), ("p_red", "#a8231f"), ("p_gold", "#b78c3a"), ("p_amber", "#3a1a08"), ("p_green", "#10371c"), ("p_steel", "#a4a9ad"), ("p_pink", "#d24b86"), ("p_blue", "#2a5cb4"), ("p_yellow", "#e2ab2c"), ("p_purple", "#6a38a2"), ("p_orange", "#d8701f")):
    item(_n, 40, 40, _c, "film")(lambda c: None)


# --- the sheet ---------------------------------------------------------------------------------------------------

def pack(items, gap=6):
    """Skyline: every item goes where its top ends lowest."""
    sky, rects = [(0, 0, S)], {}
    for name, w, h, *_ in sorted(items, key=lambda t: (t[1] < 600, -t[2], -t[1])):
        W, H, best = w + gap, h + gap, None
        for i in range(len(sky)):
            x, y, left, j = sky[i][0], 0, W, i
            if x + W > S:
                continue
            while left > 0:
                y = max(y, sky[j][1]); left -= sky[j][2]; j += 1
            if y + H <= S and (best is None or (y + H, x) < best[:2]):
                best = (y + H, x, y)
        if not best:
            return None
        _, x, y = best; rects[name] = (x + gap // 2, y + gap // 2, w, h)
        out = []
        for a, b, c in sky:
            if a + c <= x or a >= x + W:
                out.append((a, b, c)); continue
            if a < x:
                out.append((a, b, x - a))
            if a + c > x + W:
                out.append((x + W, b, a + c - x - W))
        out.append((x, y + H, W)); out.sort(); sky = [out[0]]
        for a, b, c in out[1:]:
            if sky[-1][1] == b:
                sky[-1] = (sky[-1][0], b, sky[-1][2] + c)
            else:
                sky.append((a, b, c))
    print("sheet used to", max(b for _, b, _ in sky), "of", S, "area %.0f%%" % (100 * sum(w * h for _, w, h, *_ in items) / S / S))
    return rects


GLOSS = {"paper": 0.18, "card": 0.16, "film": 0.55, "paint": 0.40, "metal": 0.52, "cloth": 0.12, "glow": 0.80, "cut": 0.45}


def main(out):
    os.makedirs(out, exist_ok=True)
    # One factor on every picture, as large as the sheet allows.
    for grow in np.arange(1.0, 0.7, -0.02):
        sized = [(n, round(w * grow), round(h * grow), *rest) for n, w, h, *rest in ITEMS]
        rects = pack(sized)
        if rects:
            break
    ITEMS[:] = sized
    print("scale %.2f" % grow)
    bc = np.full((S, S, 4), 0.25, np.float32); bc[..., 3] = 1
    ht = np.zeros((S, S), np.float32); mos = np.zeros((S, S, 4), np.float32); mos[..., 1] = 1; mos[..., 3] = 0.4
    for i, (name, w, h, base, fn, kind) in enumerate(ITEMS):
        c = (Cut if kind == "cut" else Card)(w, h, base); fn(c)
        a = np.asarray(c.im, np.float32) / 255; alpha = np.ones((h, w), np.float32)
        if kind == "cut":
            al = a[..., 3:]; soft = cv2.resize(a[..., :3] * al, (w, h), interpolation=cv2.INTER_AREA); alpha = cv2.resize(al[..., 0], (w, h), interpolation=cv2.INTER_AREA)
            # The colour goes on outside the cut, or the edge turns dark in the smaller copies of the picture.
            col, cover = soft.copy(), alpha.copy()
            for r in (2, 5, 12, 30, 80):
                b, k = cv2.GaussianBlur(soft, (0, 0), r), cv2.GaussianBlur(alpha, (0, 0), r); free = cover < 0.02
                col[free] = b[free]; cover[free] = k[free]
            a = col / np.maximum(cover, 1e-3)[..., None]
        else:
            a = cv2.resize(a[..., :3], (w, h), interpolation=cv2.INTER_AREA)
        rng = np.random.default_rng(700 + i)
        big, mid, fine = T.noise(rng, w, h, 3), T.noise(rng, w, h, 14), T.noise(rng, w, h, max(8, h // 3))
        if name == "balls":
            a = np.full((h, w, 3), 0.8, np.float32)
        dust, height = np.zeros((h, w), np.float32), 0.10 * fine
        if kind != "glow":
            a = a * 0.86 + 0.012; grey = a.mean(2, keepdims=True); a = grey + (a - grey) * 0.95; a *= (0.93 + 0.14 * mid)[..., None]
            yy = np.linspace(0, 1, h, dtype=np.float32)[:, None]
            dust = np.clip(0.55 * big + 0.35 * fine - 0.38 + 0.25 * np.maximum(0, yy - 0.7), 0, 1) * (0.34 if kind != "cut" else 0.2)
            a = a * (1 - dust[..., None]) + np.array((0.30, 0.27, 0.23), np.float32) * dust[..., None]
        if kind == "film":
            height = height * 0.3 + T.noise(rng, w, h, 5, 0.6) * 1.0
        elif kind == "paper":
            fold = np.abs(T.noise(rng, w, h, 4) - 0.5) * 2; height += fold * 2.2; a *= (0.9 + 0.12 * fold)[..., None]
        elif kind == "cloth":
            sag = np.sin(np.linspace(0, 26, w))[None] * np.linspace(1, 0.3, h)[:, None] + 2 * T.noise(rng, w, h, 3, 3); height += sag * 1.6; a *= (0.92 + 0.05 * sag)[..., None]
        x, y, *_ = rects[name]; g = 3; pad = lambda q: cv2.copyMakeBorder(q.astype(np.float32), g, g, g, g, cv2.BORDER_REPLICATE)
        win = np.s_[y - g:y + h + g, x - g:x + w + g]
        bc[win + (np.s_[:3],)] = pad(a); bc[win + (3,)] = pad(alpha) if kind == "cut" else 1
        ht[win] = pad(cv2.GaussianBlur(height.astype(np.float32), (0, 0), 1.2))
        metal = 0.85 if name in ("p_gold", "p_steel") else 0.6 if name in ("c_tinsel", "can") else 0.35 if kind == "metal" else 0
        gloss = {"c_tinsel": 0.8, "c_web": 0.1, "c_tally": 0.1, "p_gold": 0.75, "p_steel": 0.7, "p_white": 0.6, "p_black": 0.75, "p_amber": 0.92, "p_green": 0.92}.get(name, 0.72 if name.startswith("p_") else GLOSS[kind])
        mos[win + (0,)] = metal; mos[win + (3,)] = pad(np.clip(gloss - 0.55 * dust - 0.1 * mid * (kind != "glow"), 0.04, 0.95))
    gy, gx = np.gradient(ht); n = np.dstack((-gx * 1.3, gy * 1.3, np.ones_like(gx))); n /= np.linalg.norm(n, axis=2, keepdims=True)
    save = lambda a, k: Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)).save(os.path.join(out, "T_Env_Karaoke_%s.png" % k))
    save(bc, "BC"); save(n * 0.5 + 0.5, "N"); save(mos, "MOS")
    json.dump({"size": S, "rects": rects}, open(os.path.join(out, "rects.json"), "w"), indent=0)
    print(len(ITEMS), "pictures")


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else os.path.join(GOC, ".tmp", "asset-work", "stage", "karaoke", "tex"))
