"""Drawings for hq_paint.py that hang on walls or stick on bottles: paintings, a school certificate, house rules, labels. All invented, drawn here from
nothing but shapes and the fonts of the game; always the same picture for the same size.

Each drawing is a function (width, height) -> float rgba, rows from the top. `python -X utf8 -I hq_pictures.py <out.jpg>` shows all of them.
"""
import math
import random

import numpy as np
from PIL import Image, ImageDraw, ImageFilter


def font(name, size):
    import hq_paint
    return hq_paint.font(name, max(6, int(size)))


def blend(a, b, t): return tuple(int(round(x + (y - x) * t)) for x, y in zip(a, b))


def fade(w, h, stops):
    """Vertical run of colours: [(height 0..1, colour)]."""
    y = np.linspace(0, 1, h)
    rows = np.stack([np.interp(y, [s[0] for s in stops], [s[1][i] for s in stops]) for i in range(3)], 1)
    return Image.fromarray(np.repeat(rows[:, None], w, 1).astype(np.uint8), "RGB")


def oil(im, brush, seed, weave=0.05):
    """Makes flat shapes look brushed: strokes of one colour, a little uneven, on canvas."""
    w, h = im.size
    rng = np.random.default_rng(seed)
    a = np.asarray(im.filter(ImageFilter.ModeFilter(brush | 1)), np.float32) / 255
    coarse = Image.fromarray((rng.random((h // 14 + 1, w // 14 + 1)) * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)
    fine = Image.fromarray((rng.random((h // 3 + 1, w // 9 + 1)) * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)
    n = (np.asarray(coarse, np.float32) / 255 - 0.5) * 0.10 + (np.asarray(fine, np.float32) / 255 - 0.5) * 0.12
    y, x = np.mgrid[:h, :w]
    n += weave * 0.5 * (np.sin(x * math.pi / 1.5) * 0.5 + np.sin(y * math.pi / 1.5) * 0.5) * 0.5
    return done(np.clip(a * (1 + n[:, :, None]), 0, 1))


def done(a): return np.concatenate([a, np.ones((*a.shape[:2], 1), np.float32)], 2).astype(np.float32)


def countryside(w, h):
    """Rice fields at dusk with a river, a thatched house and coconut palms: the painting that hangs over many a sideboard."""
    W, H = 1200, max(300, int(1200 * h / w))
    r = random.Random(7)
    im = fade(W, H, [(0, (112, 140, 150)), (0.25, (186, 182, 150)), (0.42, (232, 184, 120)), (0.46, (236, 200, 146)), (1, (120, 128, 70))])
    d = ImageDraw.Draw(im)
    far = 0.45 * H
    d.ellipse((W * 0.62, far - 0.17 * H, W * 0.62 + 0.13 * H, far - 0.04 * H), fill=(250, 226, 170))
    for k, (c, up) in enumerate((((150, 158, 160), 0.17), ((122, 138, 138), 0.12), ((92, 114, 98), 0.06))):
        pts = [(0, far)]
        for i in range(61):
            x = W * i / 60
            pts.append((x, far - H * up * (0.45 + 0.55 * abs(math.sin(i * 0.21 + k * 1.7)) * (0.7 + 0.3 * math.sin(i * 0.63 + k)))))
        d.polygon(pts + [(W, far)], fill=c)
    for i in range(22):                                        # field after field, wider towards the eye
        t0, t1 = (i / 22) ** 1.8, ((i + 1) / 22) ** 1.8
        y0, y1 = far + (H - far) * t0, far + (H - far) * t1
        base = blend((150, 150, 78), (74, 98, 42), t0 ** 0.6)
        d.rectangle((0, y0, W, y1 + 1), fill=blend(base, (190, 168, 84), 0.45 * (i % 3 == 1)))
        d.line([(0, y0), (W, y0)], fill=(70, 74, 36), width=1 + int(4 * t0))
    bank = [(0.50, 0.0), (0.47, 0.10), (0.56, 0.22), (0.44, 0.42), (0.52, 0.68), (0.40, 1.0)]
    bend = lambda y: next(a + (b - a) * (0.5 - 0.5 * math.cos(math.pi * (y - p) / (q - p))) for (a, p), (b, q) in zip(bank, bank[1:]) if y <= q + 1e-9)
    bank = [(bend(i / 40), i / 40) for i in range(41)]
    left = [(W * x, far + (H - far) * y) for x, y in bank]
    right = [(W * (x + 0.012 + 0.30 * y ** 1.3), far + (H - far) * y) for x, y in bank]
    d.polygon(left + right[::-1], fill=(196, 176, 140))
    for i in range(130):
        y = r.random() ** 0.7
        x = np.interp(y, [b[1] for b in bank], [b[0] for b in bank]) + r.random() * (0.012 + 0.30 * y ** 1.3)
        q = far + (H - far) * y
        d.line([(W * x - 6 - 40 * y, q), (W * x + 6 + 40 * y, q)], fill=r.choice([(224, 200, 156), (142, 146, 128), (236, 190, 130)]), width=1 + int(4 * y))

    def palm(x, foot, tall, lean):
        top = (x + lean, foot - tall)
        mid = (x + lean * 0.25, foot - tall * 0.5)
        pts = [((1 - t) ** 2 * x + 2 * t * (1 - t) * mid[0] + t * t * top[0], (1 - t) ** 2 * foot + 2 * t * (1 - t) * mid[1] + t * t * top[1]) for t in np.linspace(0, 1, 20)]
        d.line(pts, fill=(70, 54, 38), width=max(3, int(tall * 0.035)), joint="curve")
        for k in range(11):
            a = math.radians(-200 + k * 22 + r.uniform(-5, 5))
            long = tall * r.uniform(0.34, 0.44)
            arc = [(top[0] + math.cos(a) * long * t, top[1] + math.sin(a) * long * t * 0.7 + long * 0.65 * t * t) for t in np.linspace(0, 1, 9)]
            c = r.choice([(50, 74, 34), (66, 90, 40), (38, 60, 32)])
            d.line(arc, fill=c, width=max(2, int(tall * 0.022)), joint="curve")
            for q in arc[2:]:
                for s in (-1, 1):
                    d.line([q, (q[0] + s * tall * 0.03, q[1] + tall * 0.06)], fill=c, width=max(1, int(tall * 0.012)))

    hut = (W * 0.17, far + (H - far) * 0.30)
    s = H * 0.0026
    d.rectangle((hut[0] - 62 * s, hut[1] - 42 * s, hut[0] + 62 * s, hut[1]), fill=(150, 118, 76))
    d.rectangle((hut[0] - 12 * s, hut[1] - 32 * s, hut[0] + 10 * s, hut[1]), fill=(62, 44, 30))
    d.rectangle((hut[0] + 26 * s, hut[1] - 30 * s, hut[0] + 46 * s, hut[1] - 14 * s), fill=(236, 190, 96))
    d.polygon([(hut[0] - 78 * s, hut[1] - 36 * s), (hut[0] - 42 * s, hut[1] - 84 * s), (hut[0] + 42 * s, hut[1] - 84 * s), (hut[0] + 78 * s, hut[1] - 36 * s)], fill=(112, 84, 50))
    for i in range(24):
        x = hut[0] + (-42 + i * 84 / 23) * s
        d.line([(x, hut[1] - 84 * s), (hut[0] + (x - hut[0]) * 1.85, hut[1] - 36 * s)], fill=r.choice([(92, 68, 40), (134, 102, 62)]), width=2)
    palm(W * 0.07, far + (H - far) * 0.38, H * 0.50, W * 0.03)
    palm(W * 0.29, far + (H - far) * 0.26, H * 0.36, -W * 0.015)
    palm(W * 0.90, far + (H - far) * 0.60, H * 0.62, -W * 0.05)
    palm(W * 0.965, far + (H - far) * 0.50, H * 0.46, W * 0.012)
    b = (W * 0.60, far + (H - far) * 0.56)                      # a sampan and somebody under a conical hat
    d.polygon([(b[0] - 0.075 * W, b[1] - 6), (b[0] + 0.075 * W, b[1] - 8), (b[0] + 0.05 * W, b[1] + 13), (b[0] - 0.05 * W, b[1] + 13)], fill=(70, 50, 36))
    d.polygon([(b[0] - 12, b[1] - 34), (b[0] + 12, b[1] - 34), (b[0] + 15, b[1]), (b[0] - 15, b[1])], fill=(96, 60, 74))
    d.polygon([(b[0] - 24, b[1] - 34), (b[0], b[1] - 54), (b[0] + 24, b[1] - 34)], fill=(222, 198, 140))
    d.line([(b[0] + 12, b[1] - 26), (b[0] + 70, b[1] + 26)], fill=(60, 44, 30), width=4)
    for i in range(300):                                       # young rice in front
        x, y = r.random() * W, H * r.uniform(0.86, 1.02)
        if 0.40 * W < x < 0.73 * W:
            continue
        d.line([(x, y), (x + r.uniform(-14, 14), y - r.uniform(18, 52))], fill=r.choice([(94, 118, 46), (132, 142, 62), (66, 88, 36)]), width=3)
    return oil(im, 7, 11)


def lotus(w, h):
    """Lotus flowers on faded silk."""
    H = 1200
    W = max(300, int(H * w / h))
    r = random.Random(3)
    im = fade(W, H, [(0, (206, 202, 172)), (0.6, (190, 194, 160)), (1, (128, 150, 124))])
    d = ImageDraw.Draw(im)

    def leaf(x, y, a, b, c):
        d.ellipse((x - a, y - b, x + a, y + b), fill=c)
        for k in range(16):
            q = k * math.tau / 16
            d.line([(x, y), (x + math.cos(q) * a * 0.93, y + math.sin(q) * b * 0.93)], fill=blend(c, (196, 208, 160), 0.35), width=3)
        d.ellipse((x - a * 0.06, y - b * 0.08, x + a * 0.06, y + b * 0.08), fill=blend(c, (210, 214, 160), 0.6))

    def stem(x0, y0, x1, y1, c=(92, 116, 78)):
        m = ((x0 + x1) / 2 + (y0 - y1) * 0.05, (y0 + y1) / 2)
        d.line([((1 - t) ** 2 * x0 + 2 * t * (1 - t) * m[0] + t * t * x1, (1 - t) ** 2 * y0 + 2 * t * (1 - t) * m[1] + t * t * y1) for t in np.linspace(0, 1, 24)], fill=c, width=10, joint="curve")

    def petal(x, y, long, wide, angle, tip, foot):
        n = 26
        for t in range(n):                                     # paler and narrower towards the foot
            k = 1 - t / n
            pts = []
            for i in range(25):
                q = i / 24
                bulge = math.sin(math.pi * q ** 0.8) * wide * k
                pts.append((q * long * (0.35 + 0.65 * k), bulge))
            pts += [(p, -b) for p, b in reversed(pts)]
            ca, sa = math.cos(angle), math.sin(angle)
            d.polygon([(x + p * ca - b * sa, y + p * sa + b * ca) for p, b in pts], fill=blend(foot, tip, k ** 1.6))

    def flower(x, y, s, open_):
        pink, pale = (206, 96, 122), (244, 226, 214)
        for k in range(9):
            petal(x, y, s * 1.02, s * 0.21, math.radians(-180 - 14 + k * 26), blend(pink, (176, 70, 100), 0.35), pale)
        for k in range(7):
            petal(x, y - s * 0.03, s * 0.95, s * 0.22, math.radians(-165 + k * 25), pink, pale)
        if open_:
            d.ellipse((x - s * 0.20, y - s * 0.36, x + s * 0.20, y - s * 0.16), fill=(214, 188, 84))
            for k in range(9):
                d.ellipse((x - s * 0.16 + k * s * 0.036, y - s * (0.29 + 0.03 * (k % 2)), x - s * 0.13 + k * s * 0.036, y - s * (0.26 + 0.03 * (k % 2))), fill=(116, 124, 56))
        for k in range(4):
            petal(x, y + s * 0.03, s * 0.70, s * 0.20, math.radians(-150 + k * 40), blend(pink, pale, 0.25), pale)

    for x, y, a, b, c in ((0.16, 0.60, 0.24, 0.07, (92, 124, 92)), (0.86, 0.52, 0.22, 0.06, (104, 134, 100))):
        stem(W * x, H * y, W * (x + 0.04), H * 1.02)
        leaf(W * x, H * y, W * a, H * b, c)
    stem(W * 0.52, H * 0.40, W * 0.50, H * 1.02)
    stem(W * 0.74, H * 0.22, W * 0.70, H * 1.02)
    stem(W * 0.27, H * 0.30, W * 0.34, H * 1.02)
    for x, y, a, b, c in ((0.72, 0.80, 0.34, 0.10, (66, 98, 66)), (0.22, 0.90, 0.36, 0.11, (56, 86, 58))):
        leaf(W * x, H * y, W * a, H * b, c)
    flower(W * 0.52, H * 0.44, W * 0.34, True)
    petal(W * 0.27, H * 0.32, W * 0.20, W * 0.055, math.radians(-96), (202, 88, 116), (240, 214, 204))      # a bud
    petal(W * 0.27, H * 0.32, W * 0.17, W * 0.035, math.radians(-80), (216, 120, 140), (244, 226, 214))
    flower(W * 0.74, H * 0.225, W * 0.17, False)
    d.rectangle((W * 0.075, H * 0.055, W * 0.135, H * 0.055 + W * 0.075), fill=(168, 44, 36))
    d.line([(W * 0.09, H * 0.055 + W * 0.02), (W * 0.12, H * 0.055 + W * 0.02), (W * 0.105, H * 0.055 + W * 0.055)], fill=(226, 206, 170), width=4)
    return oil(im, 5, 5, 0.09)


def paper(im, seed, stain=0.10):
    """Old paper: yellowed at the rim, a few brown spots."""
    a = np.asarray(im.convert("RGB"), np.float32) / 255
    h, w = a.shape[:2]
    rng = np.random.default_rng(seed)
    n = np.asarray(Image.fromarray((rng.random((9, 12)) * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC), np.float32) / 255
    y, x = np.mgrid[:h, :w]
    rim = np.minimum(np.minimum(x, w - 1 - x) / w, np.minimum(y, h - 1 - y) / h)
    t = np.clip(stain * 1.3 * np.clip(1 - rim * 9, 0, 1) + stain * np.clip(n - 0.45, 0, 1) * 1.6, 0, 1)[:, :, None]
    return done(np.clip(a * (1 - t) + a * np.array([0.80, 0.66, 0.44], np.float32) * t, 0, 1))


def award(w, h):
    """School certificate, invented school and pupil."""
    W, H = 1200, max(300, int(1200 * h / w))
    im = Image.new("RGB", (W, H), (240, 231, 205))
    d = ImageDraw.Draw(im)
    red, gold, ink = (172, 32, 30), (196, 148, 52), (44, 40, 48)
    for i, c in enumerate((red, gold, red)):
        q = 18 + i * 15
        d.rectangle((q, q, W - q, H - q), outline=c, width=9 if i != 1 else 5)
    for x in range(74, W - 60, 42):
        for y in (66, H - 66):
            d.ellipse((x - 9, y - 9, x + 9, y + 9), outline=gold, width=3)
    for y in range(110, H - 90, 42):
        for x in (66, W - 66):
            d.ellipse((x - 9, y - 9, x + 9, y + 9), outline=gold, width=3)
    put = lambda y, t, f, s, c: d.text((W / 2, H * y), t, font=font(f, H * s), fill=c, anchor="mm")
    put(0.20, "TRƯỜNG TIỂU HỌC BẾN SƯƠNG", "bold", 0.052, ink)
    put(0.36, "GIẤY KHEN", "bold", 0.155, red)
    put(0.51, "Khen tặng em", "regular", 0.05, ink)
    put(0.60, "Lê Minh An  –  Lớp 4B", "bold", 0.075, ink)
    put(0.70, "Đạt danh hiệu Học sinh giỏi, năm học 2018 – 2019", "regular", 0.048, ink)
    d.text((W * 0.73, H * 0.79), "Hiệu trưởng", font=font("regular", H * 0.042), fill=ink, anchor="mm")
    d.line([(W * (0.66 + 0.013 * i), H * (0.875 + 0.022 * math.sin(i * 1.9))) for i in range(12)], fill=(30, 44, 130), width=5, joint="curve")
    d.ellipse((W * 0.60, H * 0.76, W * 0.60 + H * 0.17, H * 0.93), outline=(190, 40, 40), width=6)
    d.ellipse((W * 0.60 + H * 0.025, H * 0.785, W * 0.60 + H * 0.145, H * 0.905), outline=(190, 40, 40), width=3)
    return paper(im, 21, 0.22)


def rules(w, h):
    """House rules of a karaoke bar."""
    H = 1200
    W = max(300, int(H * w / h))
    im = fade(W, H, [(0, (96, 18, 34)), (1, (58, 12, 30))])
    d = ImageDraw.Draw(im)
    gold, pale = (222, 178, 88), (238, 226, 204)
    d.rectangle((26, 26, W - 26, H - 26), outline=gold, width=7)
    d.rectangle((42, 42, W - 42, H - 42), outline=gold, width=2)
    d.text((W / 2, H * 0.105), "NỘI QUY", font=font("bold", W * 0.14), fill=gold, anchor="mm")
    d.text((W / 2, H * 0.198), "PHÒNG HÁT", font=font("bold", W * 0.085), fill=gold, anchor="mm")
    d.line([(W * 0.2, H * 0.248), (W * 0.8, H * 0.248)], fill=gold, width=4)
    lines = ("Không hút thuốc trong phòng", "Không mang chất cháy, chất nổ", "Giữ gìn micro, màn hình, bàn ghế", "Làm vỡ ly: 20.000 đồng một chiếc", "Hát nhỏ lại sau 22 giờ", "Có cháy: theo đèn LỐI THOÁT", "Thanh toán tại quầy tầng trệt")
    for i, t in enumerate(lines):
        y = H * (0.31 + 0.081 * i)
        d.ellipse((W * 0.085, y - W * 0.028, W * 0.141, y + W * 0.028), fill=gold)
        d.text((W * 0.113, y), str(i + 1), font=font("bold", W * 0.036), fill=(74, 14, 30), anchor="mm")
        d.text((W * 0.175, y), t, font=font("cond", W * 0.062), fill=pale, anchor="lm")
    d.text((W / 2, H * 0.92), "Chúc quý khách hát hay!", font=font("cond", W * 0.06), fill=gold, anchor="mm")
    return paper(im, 9, 0.10)


def label(title, below, foot, ground=(226, 214, 184), ink=(120, 30, 26)):
    """Paper label for a bottle."""
    def draw(w, h):
        W = 700
        H = max(200, int(700 * h / w))
        im = Image.new("RGB", (W, H), ground)
        d = ImageDraw.Draw(im)
        k = min(W, H)
        d.rectangle((k * 0.03, k * 0.03, W - k * 0.03, H - k * 0.03), outline=ink, width=max(3, k // 70))
        size = min(H * 0.24, W * 1.22 / max(len(title), 1))
        d.text((W / 2, H * 0.34), title, font=font("bold", size), fill=ink, anchor="mm")
        d.line([(W * 0.18, H * 0.53), (W * 0.82, H * 0.53)], fill=ink, width=max(2, k // 100))
        d.text((W / 2, H * 0.66), below, font=font("cond", min(H * 0.14, W * 1.7 / max(len(below), 1))), fill=(48, 42, 36), anchor="mm")
        d.text((W / 2, H * 0.83), foot, font=font("cond", min(H * 0.10, W * 1.7 / max(len(foot), 1))), fill=(48, 42, 36), anchor="mm")
        return paper(im, len(title), 0.25)
    return draw


if __name__ == "__main__":
    import os
    import sys
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    shown = [countryside(1200, 700), award(1200, 700), lotus(520, 760), rules(520, 760), label("RƯỢU NẾP", "NẤU MEN LÁ  ·  BẾN SƯƠNG", "500 ml  ·  29,5 % vol")(600, 500)]
    H = 700
    ims = [Image.fromarray((a[:, :, :3] * 255).astype(np.uint8)) for a in shown]
    ims = [i.resize((int(i.size[0] * H / i.size[1]), H), Image.LANCZOS) for i in ims]
    out = Image.new("RGB", (sum(i.size[0] + 10 for i in ims), H), (60, 60, 64))
    x = 0
    for i in ims:
        out.paste(i, (x, 0)); x += i.size[0] + 10
    out.save(sys.argv[1], quality=90)
