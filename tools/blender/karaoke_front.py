"""The front of the karaoke house towards the alley, drawn as somebody in the street sees it: x to the right (east), -Y towards
him, y = 0 on the face of the wall, x = 0 at the middle door of the stage. The game stands it at (0, 6.85) looking south.
"""
import math
import random

from karaoke_lib import *  # noqa: F401,F403
from karaoke_lib import CUT, GLOW, K, L, M, S, V, at, rot  # noqa: F401
from karaoke_props import add, foil, lightbox, pic, shards  # noqa: F401

TOP, PANEL = 10.4, (-8.7, 5.7, 3.35, 9.45)               # height of the house; the board that carries the name: x0, x1, z0, z1
HOLES = [(-1.0, 3.0, 0.0, 2.8), (6.9, 10.1, 0.0, 2.6)]    # the way in and the garage


@piece("Kr_Front_Wall", group="mặt tiền", structural=True, note="Mặt tiền 24 x 11 m; gốc giữa cửa sân, trên mặt tường")
def _():
    def fn(P):
        y = -0.07
        # Ground floor from the left: rendered wall of the staff room, the dressed-up middle, the garage.
        P.rects(-12, -8.2, 0, 3.05, y, "KrLimeTeal", [(-11.1, -9.3, 1.15, 2.35)], 0.14, "KrLimeCream"); P.quad([(-11.1, y + 0.13, 1.15), (-9.3, y + 0.13, 1.15), (-9.3, y + 0.13, 2.35), (-11.1, y + 0.13, 2.35)], "GlassDark")
        P.rects(-8.2, 5.2, 0, 3.05, y, "KrLacquerBlack", [HOLES[0]], 0.0); P.rects(5.2, 12, 0, 3.05, y, "KrCement", [HOLES[1]], 0.0)
        for a, b, top in ((-1.0, 3.0, 2.8), (6.9, 10.1, 2.6)):    # reveals through the wall
            P.quad([(a, y, 0), (a, 0.16, 0), (a, 0.16, top), (a, y, top)], "KrFloorBlack" if a < 0 else "KrCement"); P.quad([(b, 0.16, 0), (b, y, 0), (b, y, top), (b, 0.16, top)], "KrFloorBlack" if a < 0 else "KrCement"); P.quad([(a, y, top), (a, 0.16, top), (b, 0.16, top), (b, y, top)], "KrLacquerBlack" if a < 0 else "KrCement")
            P.quad([(a, y, 0.004), (b, y, 0.004), (b, 0.16, 0.004), (a, 0.16, 0.004)], "KrFloorBlack" if a < 0 else "KrScreed")
        # Above: old plaster, windows behind iron cages left and right of the board.
        wins = [(-11.4, -9.6, 5.1, 6.5), (-11.4, -9.6, 8.2, 9.6), (6.9, 8.7, 5.1, 6.5), (9.6, 11.4, 5.1, 6.5), (6.9, 8.7, 8.2, 9.6), (9.6, 11.4, 8.2, 9.6)]
        P.rects(-12, 12, 3.05, TOP, y, "KrLimeCream", wins, 0.14, "KrLimeCream")
        for a, b, lo, hi in wins:
            P.quad([(a, y + 0.13, lo), (b, y + 0.13, lo), (b, y + 0.13, hi), (a, y + 0.13, hi)], "GlassDark")
        for z in (4.0, 7.2):
            P.box((0, y - 0.03, z), (24, 0.06, 0.16), "KrCement", 0.0, drop=("+y",))
        P.box((0, 0.10, TOP + 0.30), (24.0, 0.42, 0.60), "KrCement", 0.0, drop=("-z",)); P.box((0, 0.08, TOP + 0.62), (24.1, 0.54, 0.07), "KrCement", 0.0)
        for s in (-1, 1):                                          # both ends of the house stand free above the neighbours
            q = [(s * 12, y, 0), (s * 12, 2.6, 0), (s * 12, 2.6, TOP), (s * 12, y, TOP)]; P.quad(q if s > 0 else q[::-1], "KrLimeCream")
        P.quad([(-12, y, TOP), (12, y, TOP), (12, 2.6, TOP), (-12, 2.6, TOP)], "KrCement")
        # The box of the board: a frame of steel closed with dark sheets.
        x0, x1, z0, z1 = PANEL; f = y - 0.36
        P.quad([(x0, f, z0), (x1, f, z0), (x1, f, z1), (x0, f, z1)], "KrPaintNavy"); P.quad([(x0, y, z0), (x0, f, z0), (x0, f, z1), (x0, y, z1)], "KrLacquerBlack"); P.quad([(x1, f, z0), (x1, y, z0), (x1, y, z1), (x1, f, z1)], "KrLacquerBlack")
        P.quad([(x0, f, z1), (x1, f, z1), (x1, y, z1), (x0, y, z1)], "KrLacquerBlack"); P.quad([(x0, y, z0), (x1, y, z0), (x1, f, z0), (x0, f, z0)], "KrLacquerBlack")
        # A canopy over the door, light in its underside.
        P.box((1.0, y - 0.62, 3.10), (6.4, 1.22, 0.20), "KrLacquerBlack", 0.0); P.box((1.0, y - 1.235, 3.10), (6.42, 0.02, 0.24), "KrGold", 0.0)
    return {"": (fn, dict(lods=1, lightmap=True))}


@add("Front_Trim", "mặt tiền", note="Trụ vàng, chân tường, ống neon, song cửa, đèn dưới mái hắt")
def _(P):
    y = -0.07
    for a, b in ((-8.2, -1.12), (3.12, 5.2)):                      # tall lacquer panels between gold bars
        n = max(1, round((b - a) / 1.15)); w = (b - a) / n
        for i in range(n):
            cushion(P, a + i * w + 0.05, a + (i + 1) * w - 0.05, 0.34, 2.90, "KrLacquerPurple", 0.03, 0.02, y)
        for i in range(n + 1):
            P.box((a + i * w, y - 0.03, 1.62), (0.05, 0.06, 2.72), "KrGold", 0.004, drop=("+y",))
    P.box((-4.66, y - 0.02, 0.14), (7.08, 0.05, 0.28), "KrFloorBlack", 0.0, drop=("+y", "-z")); P.box((4.16, y - 0.02, 0.14), (2.08, 0.05, 0.28), "KrFloorBlack", 0.0, drop=("+y", "-z"))
    for x in (-1.30, 3.30):                                        # two gold pillars that hold nothing up
        P.box((x, y - 0.22, 0.15), (0.44, 0.44, 0.30), "KrFloorBlack", 0.012, drop=("-z",)); P.lathe([(0.17, 0.30), (0.19, 0.33), (0.165, 0.40), (0.155, 0.46), (0.150, 2.62), (0.165, 2.68), (0.20, 2.76), (0.21, 2.82), (0.21, 3.0)], "KrGold", (x, y - 0.22, 0), 20, caps=(False, False))
        for i in range(3):
            P.torus((x, y - 0.22, 0.8 + i * 0.75), 0.158, 0.010, "KrNeonPink", "Z", 20, 5, keep=True)
    P.tube([V(-1.05, y - 0.02, 0.05), V(-1.05, y - 0.02, 2.78), V(-0.97, y - 0.02, 2.86), V(2.97, y - 0.02, 2.86), V(3.05, y - 0.02, 2.78), V(3.05, y - 0.02, 0.05)], 0.014, "KrNeonCyan", seg=6, keep=True, caps=True)
    for i in range(7):
        downlight(P, -1.7 + i * 0.9, y - 0.62, 2.998, "KrNeonWarm", 0.06)
    P.tube([V(-2.18, y - 1.255, 3.02), V(4.18, y - 1.255, 3.02)], 0.012, "KrNeonPink", seg=6, keep=True, caps=True)
    # Iron bars before the window of the staff, cages before those above.
    for k in range(10):
        P.box((-11.1 + 1.8 * (k + 0.5) / 10, y - 0.02, 1.75), (0.014, 0.014, 1.24), "@paint_grey", 0.0)
    for z in (1.16, 1.75, 2.34):
        P.box((-10.2, y - 0.02, z), (1.84, 0.016, 0.02), "@paint_grey", 0.0)
    for a, b, lo, hi in ((-11.4, -9.6, 5.1, 6.5), (-11.4, -9.6, 8.2, 9.6), (6.9, 8.7, 5.1, 6.5), (9.6, 11.4, 5.1, 6.5), (6.9, 8.7, 8.2, 9.6), (9.6, 11.4, 8.2, 9.6)):
        d = 0.55 if a in (-11.4, 9.6) else 0.05; f = y - d
        for z in (lo - 0.12, (lo + hi) / 2, hi + 0.12):
            P.box(((a + b) / 2, f, z), (b - a + 0.24, 0.024, 0.024), "@metal_rust", 0.0)
            for x in (a - 0.12, b + 0.12) if d > 0.1 else ():
                P.box((x, (f + y) / 2, z), (0.024, d, 0.024), "@metal_rust", 0.0)
        for k in range(12):
            P.box((a - 0.10 + (b - a + 0.2) * k / 11, f, (lo + hi) / 2), (0.012, 0.012, hi - lo + 0.22), "@metal_rust", 0.0)
        if d > 0.1:
            P.box(((a + b) / 2, y - d / 2, lo - 0.13), (b - a + 0.24, d, 0.02), "@metal_rust", 0.0); P.lathe([(0.10, 0), (0.13, 0.18), (0.14, 0.19)], "@plastic_red", ((a + b) / 2 + 0.4, y - 0.3, lo - 0.12), 12); P.greens(((a + b) / 2 + 0.4, y - 0.3, lo + 0.05), 0.3, 12, "@leaf_green", -90, 0.6)
        P.box(((a + b) / 2, y + 0.10, (lo + hi) / 2), (0.05, 0.03, hi - lo), "@paint_white", 0.0)


@add("Front_Sign", "mặt tiền", note="Chữ nổi KARAOKE, neon Ngõ Nhỏ, micro, bóng chạy viền; cùng gốc với Front_Wall")
def _(P):
    x0, x1, z0, z1 = PANEL; f = -0.43; cx = (x0 + x1) / 2
    # Letters of lit acrylic with dark sides, on a ring of light of their own.
    solid_text(P, "KARAOKE", "bungee", 2.05, "KrMicaPink", 0.16, 0.012, at(cx + 0.95, f - 0.02, 5.02), 3, 0, 1.02, "KrLacquerBlack")
    neon_text(P, "KARAOKE", "bungee", 2.05, "KrNeonWhite", 0.016, 0, 4, 1.02, at(cx + 0.95, f - 0.215, 5.02))
    neon_text(P, "Ngõ Nhỏ", "pacifico", 2.55, "KrNeonCyan", 0.030, 0, 6, 1.0, at(cx + 0.75, f - 0.09, 7.62, rot(0, -4, 0)))
    solid_text(P, "KARAOKE GIA ĐÌNH", "bold", 0.34, "KrMicaWhite", 0.04, 0.0, at(cx + 0.95, f - 0.01, 3.78), 2, 0, 1.25, "KrLacquerBlack")
    # The microphone on the left: a lit head, a body of rings.
    with P.placed(at(x0 + 1.35, f - 0.05, 6.35, rot(0, 24, 0))):
        n = P.seg(36, 12); r = 0.80; ball = [V(math.cos(2 * math.pi * i / n) * r, 0, 1.15 + math.sin(2 * math.pi * i / n) * r) for i in range(n)]
        P.tube(ball, 0.032, "KrNeonYellow", seg=6, closed=True, keep=True)
        for k in range(-3, 4):                                      # the grille
            w = math.sqrt(max(0, r * r - (k * 0.21) ** 2)); P.tube([V(-w, 0, 1.15 + k * 0.21), V(w, 0, 1.15 + k * 0.21)], 0.012, "KrNeonYellow", seg=5, keep=True); P.tube([V(k * 0.21, 0, 1.15 - w), V(k * 0.21, 0, 1.15 + w)], 0.012, "KrNeonYellow", seg=5, keep=True)
        P.tube([V(-0.62, 0, 0.52), V(0.62, 0, 0.52), V(0.62, 0, 0.30), V(-0.62, 0, 0.30)], 0.026, "KrNeonPink", seg=6, closed=True, keep=True); P.tube([V(-0.50, 0, 0.30), V(-0.27, 0, -2.0), V(0.27, 0, -2.0), V(0.50, 0, 0.30)], 0.030, "KrNeonPink", seg=6, keep=True, caps=True)
        P.tube([V(-0.14, 0, -0.15), V(0.14, 0, -0.15), V(0.14, 0, -0.62), V(-0.14, 0, -0.62)], 0.016, "KrNeonWhite", seg=5, closed=True, keep=True)
    for (x, z, s, c) in ((x1 - 1.0, 8.55, 0.62, "KrNeonYellow"), (x1 - 0.65, 6.9, 0.40, "KrNeonPink"), (x0 + 3.15, 8.85, 0.36, "KrNeonPink")):   # stars and notes
        P.tube([V(x + math.sin(k * math.pi / 5) * s * (1 if k % 2 == 0 else 0.42), f - 0.06, z + math.cos(k * math.pi / 5) * s * (1 if k % 2 == 0 else 0.42)) for k in range(10)], 0.018, c, seg=5, closed=True, keep=True)
    for x, z, s in ((x1 - 2.1, 8.95, 0.42), (x0 + 0.75, 8.75, 0.42)):
        P.tube([V(x - 0.45 * s, f - 0.06, z - s), V(x - 0.45 * s, f - 0.06, z + s * 0.7), V(x + 0.55 * s, f - 0.06, z + s), V(x + 0.55 * s, f - 0.06, z - s * 0.7)], 0.016, "KrNeonPurple", seg=5, keep=True, caps=True)
        for dx, dz in ((-0.45, -1.0), (0.55, -0.7)):
            P.tube([V(x + dx * s - 0.16 * s + math.cos(a) * 0.2 * s, f - 0.06, z + dz * s + math.sin(a) * 0.15 * s) for a in (i * math.pi / 4 for i in range(8))], 0.016, "KrNeonPurple", seg=5, closed=True, keep=True)
    # A chain of bulbs round the board; every third is out.
    px, pz, step = x1 - x0 - 0.24, z1 - z0 - 0.24, 0.205; n = int(2 * (px + pz) / step)
    for i in range(n):
        t = i * 2 * (px + pz) / n; x, z = (x0 + .12 + t, z0 + .12) if t < px else (x1 - .12, z0 + .12 + t - px) if t < px + pz else (x1 - .12 - (t - px - pz), z1 - .12) if t < 2 * px + pz else (x0 + .12, z1 - .12 - (t - 2 * px - pz))
        if P.lod < 2 or i % 3:
            P.lathe([(0.030, 0), (0.026, 0.028), (0.0, 0.040)], "KrMicaGold" if i % 3 else "%p_white", (x, f, z), 7, rot(90, 0, 0), keep=True, caps=(False, False))
    for a, b in (((x0, z0), (x1, z0)), ((x0, z1), (x1, z1))):
        P.box(((a[0] + b[0]) / 2, f - 0.01, a[1]), (b[0] - a[0] + 0.05, 0.06, 0.06), "KrGold", 0.0)


@add("Front_Led", "mặt tiền", note="Bảng chữ chạy 4,6 x 0,51 m trên mái hắt; gốc giữa, phía sau")
def _(P):
    lightbox(P, "g_led", 4.6, 0.513, "%p_black", 0.10)


@add("Front_Price", "mặt tiền", note="Hộp đèn giá 0,95 x 1,32 m")
def _(P):
    lightbox(P, "g_price", 0.95, 1.32)


@add("Front_Open", "mặt tiền", note="Đèn MỞ CỬA 0,66 x 0,32 m")
def _(P):
    lightbox(P, "g_open", 0.66, 0.316, "%p_black", 0.05)


@add("Front_Doors", "mặt tiền", note="Cửa kính hai cánh 4,0 x 2,8 m: hai vách bên, một cánh mở, một cánh vỡ; gốc giữa cửa (x = 1), trên mặt tường")
def _(P):
    y = 0.02
    for x in (-1.97, -1.02, 1.02, 1.97):
        P.box((x, y, 1.38), (0.055, 0.07, 2.76), "KrGold", 0.004)
    P.box((0, y, 2.74), (4.0, 0.07, 0.07), "KrGold", 0.004); P.box((0, y, 2.30), (4.0, 0.06, 0.05), "KrGold", 0.004)
    P.quad([(-1.97, y, 2.32), (1.97, y, 2.32), (1.97, y, 2.71), (-1.97, y, 2.71)], "GlassClear")
    for s, whole in ((-1, True), (1, False)):                      # panes at the sides; the right one is gone but for its edge
        a, b = sorted((s * 1.05, s * 1.945)); P.box(((a + b) / 2, y, 0.06), (b - a, 0.06, 0.12), "KrGold", 0.004)
        if whole:
            for q in ([(a, y, 0.12), (b, y, 0.12), (b, y, 2.28), (a, y, 2.28)],):
                P.quad(q, "GlassClear"); P.quad(q[::-1], "GlassClear")
            sheet(P, "nosmoke", 0.2, 0.2, at((a + b) / 2, y - 0.004, 1.5)); sheet(P, "camera", 0.42, 0.12, at((a + b) / 2, y - 0.004, 1.25))
        else:
            for q in ([(a, 0.12), (b, 0.12), (b, 0.50), (b - 0.2, 0.36), (b - 0.45, 0.42), (a + 0.2, 0.22), (a, 0.62)], [(a, 2.28), (a, 1.72), (a + 0.12, 1.95), (a + 0.4, 2.12), (b - 0.14, 2.06), (b, 1.62), (b, 2.28)]):
                P._emit([(x, y, z) for x, z in q], [list(range(len(q)))], [[(0, 0)] * len(q)], "GlassClear"); P._emit([(x, y, z) for x, z in q[::-1]], [list(range(len(q)))], [[(0, 0)] * len(q)], "GlassClear")
    for s, turn in ((-1, 82), (1, -96)):                           # both leaves stand open inwards
        with P.placed(at(s * 0.99, y + 0.02, 0, rot(0, 0, turn))):
            w = 0.96; c = -s * w / 2
            for z, h in ((0.09, 0.14), (2.20, 0.10)):
                P.box((c, 0, z), (w, 0.045, h), "KrGold", 0.004)
            for x in (-s * 0.03, -s * (w - 0.03)):
                P.box((x, 0, 1.14), (0.05, 0.045, 2.2), "KrGold", 0.004)
            P.cyl((-s * (w - 0.10), -0.05, 0.75), (-s * (w - 0.10), -0.05, 1.45), 0.014, "KrChrome", seg=8)
            if s < 0:
                q = [(0.05, 0, 0.16), (w - 0.05, 0, 0.16), (w - 0.05, 0, 2.15), (0.05, 0, 2.15)]; P.quad(q, "GlassClear"); P.quad(q[::-1], "GlassClear")
    shards(P, 1.4, -0.5, 0.7, 80, 17, "%p_steel", 0.05); shards(P, 1.5, 0.45, 0.5, 40, 18, "%p_steel", 0.04)


@add("Front_Carpet", "mặt tiền", note="Thảm đỏ 2,4 x 2,6 m ra tận hẻm, rách và nhàu")
def _(P):
    P.grid(lambda u, v: V((u - 0.5) * 2.2 + 0.05 * math.sin(v * 6), (v - 0.5) * 2.6, 0.012 + 0.012 * max(0, math.sin(v * 21 + u * 4)) * (1 if v < 0.45 else 0.2)), 8, 14, "KrCarpet")
    for s in (-1, 1):
        P.box((s * 1.12, 0, 0.012), (0.05, 2.6, 0.012), "%p_gold", 0.0)


@add("Front_Roller", "mặt tiền", note="Cửa cuốn ga ra 3,2 x 2,6 m kéo lên gần hết; gốc giữa cửa (x = 8,5), trên mặt tường")
def _(P):
    P.box((0, -0.16, 2.78), (3.5, 0.32, 0.36), "@paint_blue", 0.01)
    for s in (-1, 1):
        P.box((s * 1.63, -0.06, 1.32), (0.09, 0.10, 2.64), "@metal_galvanised", 0.003)
    P.rects(-1.58, 1.58, 2.36, 2.62, -0.05, "ShutterBlue"); P.box((0, -0.05, 2.35), (3.16, 0.05, 0.05), "@metal_galvanised", 0.004)
    P.tube([V(1.45, -0.09, 2.6), V(1.44, -0.09, 1.0), V(1.46, -0.09, 0.95), V(1.48, -0.09, 1.0), V(1.47, -0.09, 2.6)], 0.004, "@metal_iron", seg=4)
    solid_text(P, "GIỮ XE KHÁCH", "bold", 0.20, "%p_yellow", 0.008, m=at(0, -0.325, 2.78), res=2)


@add("Blade", "mặt tiền", note="Biển dọc hai mặt 1,0 x 5,0 m nhô ra 1,1 m khỏi tường; gốc trên tường, giữa biển, mặt nhìn sang hai bên")
def _(P):
    for z in (-1.9, 1.9):
        P.box((0, -0.16, z), (0.07, 0.34, 0.07), "@metal_iron", 0.0)
    P.box((0, -0.82, 0), (0.24, 1.02, 5.0), "KrPaintNavy", 0.0); P.box((0, -0.82, 2.52), (0.28, 1.06, 0.06), "KrGold", 0.0); P.box((0, -0.82, -2.52), (0.28, 1.06, 0.06), "KrGold", 0.0)
    for s in (-1, 1):
        side = at(s * 0.12, -0.82, 0, rot(0, 0, 90 * s))
        for i, ch in enumerate("KARAOKE"):
            solid_text(P, ch, "bungee", 0.62, "KrMicaGold" if i % 2 else "KrMicaPink", 0.05, 0.0, side @ at(0, -0.01, 1.98 - i * 0.66), 2, 0, 1.0, "KrLacquerBlack")
        with P.placed(side):
            P.tube([V(-0.45, -0.03, -2.42), V(0.45, -0.03, -2.42), V(0.45, -0.03, 2.42), V(-0.45, -0.03, 2.42)], 0.016, "KrNeonCyan", seg=5, closed=True, keep=True)


@add("Sign_Way", "biển", note="Biển chỉ đường ở chỗ nối hai ô, 3,2 x 1,26 m; gốc giữa, phía sau")
def _(P):
    P.box((0, -0.06, 0), (3.2, 0.12, 1.26), "KrLacquerBlack", 0.01); P.box((0, -0.118, 0), (3.08, 0.02, 1.14), "KrPaintNavy", 0.0)
    solid_text(P, "KARAOKE", "bungee", 0.56, "KrMicaPink", 0.05, 0.0, at(0.36, -0.13, -0.20), 3, 0, 1.0, "KrLacquerBlack"); neon_text(P, "Ngõ Nhỏ", "pacifico", 0.52, "KrNeonCyan", 0.011, 0, 5, 1.0, at(0.05, -0.16, 0.30))
    P.tube([V(-1.50, -0.14, -0.53), V(1.50, -0.14, -0.53), V(1.50, -0.14, 0.53), V(-1.50, -0.14, 0.53)], 0.010, "KrNeonPink", seg=5, closed=True, keep=True)
    with P.placed(at(-1.18, -0.15, -0.02, rot(0, 24, 0))):
        tube_line(P, arc(0, 0.18, 0.17, 0, 330, 14), 0.010, "KrNeonYellow"); tube_line(P, [V(-0.10, 0, 0.02), V(-0.05, 0, -0.40), V(0.05, 0, -0.40), V(0.10, 0, 0.02)], 0.010, "KrNeonYellow")
    tube_line(P, [V(0.95, -0.15, 0.30), V(1.32, -0.15, 0.30)], 0.012, "KrNeonYellow"); tube_line(P, [V(1.18, -0.15, 0.42), V(1.33, -0.15, 0.30), V(1.18, -0.15, 0.18)], 0.012, "KrNeonYellow")


@add("Lanterns", "mặt tiền", note="Dây bóng đèn màu 7 m vắt ngang hẻm; gốc giữa dây")
def _(P):
    top = lambda t: -0.55 * 4 * t * (1 - t); P.tube([V((i / 16 - 0.5) * 7, 0, top(i / 16)) for i in range(17)], 0.006, "@cable", seg=4, keep=True)
    for i in range(14):
        t = (i + 0.5) / 14; x, z = (t - 0.5) * 7, top(t); P.cyl((x, 0, z), (x, 0, z - 0.06), 0.012, "%p_black", seg=6)
        P.ball((x, 0, z - 0.10), (0.035, 0.035, 0.045), ("KrMicaPink", "KrMicaGold", "KrNeonCyan", "KrMicaWhite")[i % 4] if i not in (4, 9) else "%p_white", 8, keep=True)


@add("Neon_Hat", "đèn", note="Neon câu tục ngữ Hát hay không bằng hay hát, 3,2 x 1,2 m; gốc giữa, trên tường")
def _(P):
    neon_text(P, "Hát hay", "pacifico", 0.62, "KrNeonPink", 0.011, -0.05, 3, m=at(-0.55, 0, 0.30)); neon_text(P, "không bằng hay hát", "pacifico", 0.36, "KrNeonCyan", 0.0085, -0.045, 2, m=at(0.15, 0, -0.30))
    P.tube([V(-1.25, -0.045, -0.60), V(1.45, -0.045, -0.60)], 0.009, "KrNeonPurple", seg=5, keep=True, caps=True)


@add("Wet_Sign", "đồ", note="Biển gấp SÀN TRƠN 0,3 x 0,6 m")
def _(P):
    for s in (-1, 1):
        with P.placed(at(0, s * 0.10, 0.31, rot(s * -14, 0, 0))):
            P.box((0, 0, 0), (0.30, 0.014, 0.62), "@plastic_yellow", 0.004)
            solid_text(P, "SÀN TRƠN", "bold", 0.045, "%p_black", 0.002, m=at(0, -0.009, 0.16) if s < 0 else at(0, 0.009, 0.16, rot(0, 0, 180)), res=1)


@add("Gifts", "tiệc", note="Ba hộp quà 0,7 x 0,5 m")
def _(P):
    for x, y, z, w, h, c, r, a in ((-0.12, 0, 0, 0.34, 0.24, "%p_pink", "%p_gold", 8), (0.20, 0.05, 0, 0.26, 0.17, "%p_blue", "%p_white", -14), (-0.10, 0.01, 0.24, 0.22, 0.14, "%p_purple", "%p_yellow", 30)):
        with P.placed(at(x, y, z, rot(0, 0, a))):
            P.box((0, 0, h / 2), (w, w * 0.8, h), c, 0.004); P.box((0, 0, h / 2), (0.035, w * 0.8 + 0.004, h + 0.004), r, 0.0); P.box((0, 0, h / 2), (w + 0.004, 0.035, h + 0.004), r, 0.0)
            for s in (-1, 1):
                P.torus((s * 0.035, 0, h + 0.028), 0.030, 0.007, r, "Y", 12, 4)
