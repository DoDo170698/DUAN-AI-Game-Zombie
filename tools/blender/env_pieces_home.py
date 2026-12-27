"""House interior pieces of the environment kit. Same rules as env_pieces.py; furniture stands with its back to +Y.

"#name" stretches a rectangle of the Home atlas over a surface, "~name" cuts from it at a fixed scale (see env_lib).
"""
import math

from mathutils import Vector

from env_lib import V, at, rot
from env_pieces import SOCKETS, basket, piece

WV, WH = "~wood_v", "~wood_h"          # varnished furniture wood, grain up or across
SMALL, BIG = "đạo cụ nhỏ", "đạo cụ lớn"
WALL_BACK = "giữa lưng, trên mặt tường"


def textured(P, fn, nu, nv, mat):
    """A grid that shows a whole texture of its own material."""
    nu, nv = P.seg(nu, 2), P.seg(nv, 2)
    v = [Vector(fn(i / nu, j / nv)) for j in range(nv + 1) for i in range(nu + 1)]
    w = nu + 1
    f = [[j * w + i, j * w + i + 1, (j + 1) * w + i + 1, (j + 1) * w + i] for j in range(nv) for i in range(nu)]
    P._emit(v, f, [[(i % w / nu, i // w / nv) for i in q] for q in f], mat)


def front(P, rect, x0, x1, z0, z1, y):
    P.quad([(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)], "#" + rect)


def cushion(P, size, mat, n=14, e=2.6, puff=1.0):
    """A soft pillow lying flat, centred."""
    x, y, z = size
    P.loft([(-x / 2, 0, 0, y * .40, z * .08, e), (-x * .46, 0, 0, y * .46, z * .25, e), (-x * .3, 0, 0, y * .49, z * .46 * puff, e), (0, 0, 0, y * .5, z * .5 * puff, e),
            (x * .3, 0, 0, y * .49, z * .44 * puff, e), (x * .46, 0, 0, y * .45, z * .24, e), (x / 2, 0, 0, y * .39, z * .08, e)], mat, n)


def panel_door(P, w, h, mat=WV, frame=0.07, knob=1):
    """Hinged on x = 0, opens towards -Y; front at y = 0."""
    P.box((w / 2, 0.012, h / 2), (w, 0.022, h), mat, 0.004, keep=True)
    for a, b in ((0.0, 0.62), (0.62, 1.0)):
        z0, z1 = h * a + frame, h * b - (frame if b == 1 else 0)
        P.box((w / 2, -0.004, (z0 + z1) / 2), (w - 2 * frame, 0.014, z1 - z0), WV, 0.012, keep=P.lod < 2)
    P.ball((w - 0.035 if knob > 0 else 0.035, -0.02, h * 0.52), 0.014, "@metal_brass", 8)


def teapot(P, c, mat="@ceramic_white"):
    with P.placed(at(*c)):
        P.lathe([(0.04, 0), (0.06, 0.02), (0.065, 0.055), (0.045, 0.09), (0.02, 0.095), (0.012, 0.112)], mat, seg=12)
        P.tube([(0.055, 0, 0.04), (0.09, 0, 0.055), (0.105, 0, 0.09)], 0.009, mat, 5)
        P.tube([(-0.055, 0, 0.075), (-0.1, 0, 0.07), (-0.095, 0, 0.03), (-0.058, 0, 0.03)], 0.006, mat, 4)


@piece("TV_CRT", BIG, True, note="Ti vi bóng hình trên kệ gỗ thấp, 1,2 x 0,45 x 1,05 m chưa kể ăng ten. Mặt hình là M_Env_TVStatic (phát sáng, nhiễu); đổi khe này sang M_Env_Swatch khi tắt máy. Màn hình hướng +Z")
def _(P):
    P.box((0, 0, 0.44), (1.2, 0.45, 0.035), WH, 0.006, keep=True)
    P.box((0, 0.01, 0.16), (1.12, 0.41, 0.025), WH, 0.004, keep=True)
    for x in (-0.56, 0.56):
        P.box((x, 0, 0.21), (0.03, 0.43, 0.425), WV, 0.004, keep=True)
    P.box((0, 0.2, 0.29), (1.1, 0.012, 0.27), WH, keep=True)
    P.box((0.27, -0.2, 0.3), (0.5, 0.018, 0.245), WV, 0.006, keep=True); P.ball((0.06, -0.215, 0.3), 0.012, "@metal_brass", 6)
    # Things on the open side: a disc player, tapes, a tea tin.
    P.box((-0.3, -0.02, 0.205), (0.4, 0.27, 0.06), "@metal_black", 0.006); P.box((-0.3, -0.157, 0.21), (0.24, 0.005, 0.012), "@metal_galvanised")
    for i in range(5):
        P.box((-0.46 + i * 0.03, -0.03, 0.285), (0.024, 0.17, 0.1), ("@plastic_black", "@paint_red", "@cardboard", "@plastic_blue", "@paper")[i], r=rot(0, 3 * (i % 2), 0))
    P.lathe([(0.04, 0), (0.04, 0.11), (0.034, 0.12), (0.034, 0.13)], "@plastic_red", (-0.2, 0, 0.235), 10)
    # The set: bezel, curved screen, deep tapering back.
    with P.placed(at(-0.1, 0.0, 0.4575, rot(0, 0, 4))):
        w, h, y = 0.31, 0.5, -0.19
        P.box((0, y + 0.045, h / 2 + 0.012), (2 * w, 0.09, h - 0.02), "@plastic_black", 0.014, keep=True, drop=("-y",))
        ring = lambda sx, sz, yy, cz: [V(-sx, yy, cz - sz), V(sx, yy, cz - sz), V(sx, yy, cz + sz), V(-sx, yy, cz + sz)]
        P.ring_surface([ring(0.30, 0.235, y + 0.09, 0.262), ring(0.27, 0.205, y + 0.2, 0.25), ring(0.17, 0.125, y + 0.37, 0.19), ring(0.16, 0.115, y + 0.40, 0.185)], "@plastic_black")
        ox0, ox1, oz0, oz1 = -0.275, 0.165, 0.09, 0.455
        P.rects(-w, w, 0.022, h + 0.002, y, "@plastic_black", [(ox0, ox1, oz0, oz1)], 0.022)
        cx, cz = (ox0 + ox1) / 2, (oz0 + oz1) / 2
        textured(P, lambda u, v: (ox0 + (ox1 - ox0) * u, y + 0.022 - 0.024 * (1 - (2 * u - 1) ** 2) * (1 - (2 * v - 1) ** 2), oz0 + (oz1 - oz0) * v), 8, 6, "TVStatic")
        for z in (0.4, 0.32):
            P.cyl((0.24, y, z), (0.24, y - 0.024, z), 0.026, "@metal_galvanised", 0.022, seg=12)
        for i in range(5):
            P.box((0.24, y - 0.002, 0.11 + i * 0.027), (0.09, 0.006, 0.01), "@metal_black")
        for i in range(4):
            P.box((-0.13 + i * 0.05, y - 0.004, 0.052), (0.028, 0.01, 0.014), "@metal_galvanised")
        P.box((0.2, y - 0.003, 0.052), (0.014, 0.008, 0.01), "GlowRed", keep=P.lod == 0)
        # Lace cloth, rabbit ears.
        P.grid(lambda u, v: (0.52 * (u - 0.5), y + 0.012 + 0.2 * v, h + 0.006 + 0.004 * math.sin(u * 14)), 6, 1, "@cloth_white")
        P.grid(lambda u, v: (0.52 * (u - 0.5), y - 0.006 + 0.018 * v, h + 0.006 - (1 - v) * (0.05 + 0.025 * abs(math.sin(u * 14)))), 10, 1, "@cloth_white", both=True)
        P.lathe([(0.055, 0), (0.05, 0.02), (0.02, 0.045)], "@plastic_black", (0.02, y + 0.12, h + 0.008), 10)
        for s, a in ((-1, 0.33), (1, 0.42)):
            P.cyl((0.02, y + 0.12, h + 0.04), (0.02 + s * a * 0.8, y + 0.16, h + 0.04 + a), 0.0035, "@metal_chrome", 0.002, seg=4, keep=P.lod < 2)
    P.lathe([(0.055, 0), (0.06, 0.02), (0.06, 0.2), (0.045, 0.25), (0.045, 0.31), (0.03, 0.33)], "@paint_red", (0.44, 0.02, 0.4575), 12)
    P.tube([(0.06, 0.2, 0.55), (0.1, 0.235, 0.3), (0.2, 0.23, 0.02), (0.5, 0.215, 0.01), (0.72, 0.2, 0.012)], 0.005, "@cable", 4)
    P.col((0, 0, 0.23), (1.2, 0.45, 0.46)); P.col((-0.1, 0.0, 0.7), (0.62, 0.42, 0.5))


@piece("Fan_Standing", SMALL, note="Quạt cây cao 1,25 m, lồng quạt cúi nhẹ; cánh nằm chung lưới, không quay")
def _(P):
    P.lathe([(0.19, 0), (0.195, 0.015), (0.17, 0.035), (0.06, 0.055), (0.03, 0.08)], "@plastic_green", seg=16, keep=True)
    P.cyl((0, 0, 0.06), (0, 0, 0.62), 0.016, "@metal_chrome", seg=8, keep=True); P.cyl((0, 0, 0.6), (0, 0, 0.93), 0.011, "@metal_chrome", seg=8, keep=True)
    P.lathe([(0.024, 0.57), (0.026, 0.6), (0.024, 0.64)], "@plastic_green", seg=8)
    P.box((0, -0.01, 0.9), (0.11, 0.09, 0.13), "@plastic_green", 0.02, keep=True)
    for i in range(4):
        P.box((-0.033 + i * 0.022, -0.06, 0.9), (0.014, 0.02, 0.022), "@plastic_white", r=rot(12, 0, 0), keep=P.lod == 0)
    with P.placed(at(0, -0.02, 1.05, rot(8, 0, 0))):
        with P.placed(rot(90, 0, 0)):
            P.lathe([(0.045, -0.17), (0.075, -0.15), (0.08, -0.03), (0.05, 0.0)], "@plastic_green", seg=12, keep=True)
            P.lathe([(0.04, 0.03), (0.042, 0.07), (0.02, 0.085)], "@plastic_black", seg=10, keep=True)
        for y, R in ((-0.02, 0.215), (-0.055, 0.225), (-0.1, 0.2)):
            P.torus((0, y, 0), R, 0.0045, "@metal_galvanised", seg=18, ring=3, keep=True)
        P.lathe([(0.055, 0), (0.05, 0.006)], "@plastic_green", (0, -0.112, 0), 12, rot(90, 0, 0), keep=True)
        n = (18, 12, 8)[P.lod]
        for i in range(n):
            a = 2 * math.pi * i / n; c, s = math.cos(a), math.sin(a)
            P.tube([(c * 0.05, -0.114, s * 0.05), (c * 0.2, -0.1, s * 0.2), (c * 0.225, -0.055, s * 0.225), (c * 0.212, -0.02, s * 0.212), (c * 0.07, -0.004, s * 0.07)][: 5 if P.lod == 0 else 3], 0.0022, "@metal_galvanised", 3, keep=True)
        for k in range(3):
            with P.placed(rot(0, 40 + 120 * k, 0)):
                P.grid(lambda u, v: (0.03 + 0.165 * u, -0.05 - 0.022 * (2 * v - 1) * (1 - 0.4 * u), (v - 0.5) * (0.05 + 0.11 * math.sin(math.pi * min(1, u * 0.8 + 0.1)))), 4, 2, "@plastic_blue", both=True)
    P.tube([(0, 0.18, 0.02), (0.05, 0.3, 0.006), (0.2, 0.36, 0.006), (0.3, 0.27, 0.006), (0.42, 0.33, 0.006)], 0.004, "@cable", 4)


@piece("Wardrobe_Wood", BIG, True, note="Tủ gỗ hai cánh 1,2 x 0,55 x 1,95 m, cánh trái (nhìn từ trước) hé khoảng 38 độ, bên trong còn quần áo. Cánh hé nhô ra trước 0,36 m, ngoài va chạm")
def _(P):
    w, d, z0, z1 = 0.6, 0.275, 0.12, 1.9
    P.box((0, 0.265, 1.0), (1.18, 0.015, 1.78), WV, keep=True)
    for s in (-1, 1):
        P.box((s * (w - 0.015), 0, (z0 + z1) / 2), (0.03, 0.55, z1 - z0), WV, 0.004, keep=True)
        for y in (-0.23, 0.23):
            P.box((s * 0.55, y, 0.06), (0.07, 0.07, 0.13), WV, 0.008, keep=True)
    for z, t in ((z0 + 0.02, 0.04), (z1 - 0.015, 0.03), (0.52, 0.02)):
        P.box((0, 0.01, z), (1.14, 0.51, t), WH, keep=True)
    P.box((0, -0.01, z1 + 0.025), (1.28, 0.61, 0.05), WH, 0.015, keep=True)
    P.box((0, -0.262, 0.1), (1.1, 0.02, 0.09), WH, 0.01)
    P.box((0.012, 0, 1.2), (0.02, 0.5, 1.35), WV, keep=True)
    # Closed door on the right, open one on the left; both hinged at the outer edge.
    with P.placed(at(0.012, -d, 0.17)):
        panel_door(P, 0.555, 1.69, knob=-1)
    with P.placed(at(-0.57, -d, 0.17, rot(0, 0, -38))):
        panel_door(P, 0.57, 1.69)
        P.box((0.29, 0.026, 1.1), (0.3, 0.004, 0.75), "#mirror")
    # Inside: rail, hanging clothes, folded pile.
    P.cyl((-0.57, 0.02, 1.76), (0.0, 0.02, 1.76), 0.012, "@metal_chrome", seg=6)
    for i, m in enumerate(("#shirt_check", "@cloth_white", "#blouse", "@cloth_blue", "#shirt_stripe")):
        x, ln = -0.5 + i * 0.105, 0.62 + 0.09 * (i * 7 % 3)
        P.grid(lambda u, v: (x + 0.02 * math.sin(v * 5 + i), -0.2 + 0.4 * u + 0.03 * (1 - v), 1.7 - 0.09 * abs(2 * u - 1) * v - ln * (1 - v)), 4, 3, m, both=True, thickness=0.025)
    for i, m in enumerate(("@cloth_red", "#towel", "@cloth_green")):
        P.box((-0.33 + 0.01 * i, -0.02, 0.56 + i * 0.05), (0.32, 0.36, 0.05), m, 0.015, r=rot(0, 0, i * 4 - 3))
    P.box((-0.3, -0.05, 0.22), (0.42, 0.32, 0.16), "@cardboard", 0.004)
    # On top: a suitcase and a rolled mat.
    P.box((0.22, 0.02, 2.035), (0.55, 0.4, 0.16), "#suitcase", 0.03); P.cyl((-0.5, 0.03, 2.01), (-0.12, 0.09, 2.01), 0.065, "~mat", seg=10)
    P.col((0, 0, 0.97), (1.2, 0.55, 1.94))


@piece("Bed_Wood", BIG, True, note="Giường gỗ 1,6 x 2,05 m, đầu giường ở -Z (sau). Chiếu xô lệch, một gối lật, chăn tụt một góc. Va chạm cao 0,48 m")
def _(P):
    for sx in (-1, 1):
        P.box((sx * 0.77, 0.98, 0.5), (0.08, 0.07, 1.0), WV, 0.01, keep=True); P.ball((sx * 0.77, 0.98, 1.03), 0.045, WV, 10)
        P.box((sx * 0.77, -0.98, 0.29), (0.08, 0.07, 0.58), WV, 0.01, keep=True)
        P.box((sx * 0.77, 0, 0.33), (0.04, 1.92, 0.17), WH, 0.006, keep=True)
    P.box((0, 0.98, 0.94), (1.5, 0.045, 0.1), WH, 0.012, keep=True); P.box((0, 0.98, 0.52), (1.5, 0.04, 0.1), WH, 0.006, keep=True)
    for i in range(9):
        P.box((-0.62 + i * 0.155, 0.98, 0.73), (0.05, 0.022, 0.36), WV, 0.006, keep=P.lod < 2)
    P.box((0, -0.98, 0.4), (1.5, 0.04, 0.28), WH, 0.012, keep=True)
    for i in range(10):
        P.box((0, -0.86 + i * 0.19, 0.405), (1.5, 0.15, 0.02), "@wood_light", keep=True)
    P.grid(lambda u, v: (-0.72 + 1.46 * u + 0.05 * v, -0.93 + 1.8 * v + 0.03 * u, 0.424 + 0.018 * max(0, math.sin(v * 9 + u * 3)) ** 3 + 0.08 * max(0, u + 0.35 - 2.4 * v) ** 2 * (u > 0.6)), 8, 12, "#mat", both=True, thickness=0.004)
    with P.placed(at(-0.36, 0.7, 0.485, rot(4, -3, 6))):
        cushion(P, (0.62, 0.38, 0.13), "#pillow")
    with P.placed(at(0.42, 0.42, 0.53, rot(-24, 10, 58))):
        cushion(P, (0.6, 0.38, 0.14), "#pillow")
    # Thin blanket: pushed to the foot, one corner on the floor.
    def blanket(u, v):
        x, y = -0.55 + 1.55 * u, -0.86 + 0.78 * v + 0.14 * math.sin(u * 4)
        z = 0.46 + 0.05 * abs(math.sin(u * 9 + v * 3)) + 0.045 * abs(math.sin(v * 8 + u * 5))
        if x > 0.8:
            t = x - 0.8; z = max(0.03, z - t * 5.0); x = 0.8 + 0.03 * math.sin(v * 12) + t * 0.3
        return x, y, z
    P.grid(blanket, 16, 8, "#shirt_check", both=True, thickness=0.012)
    P.box((-0.52, -0.62, 0.09), (0.4, 0.5, 0.18), "@cardboard", 0.004, r=rot(0, 0, 12))
    for s, y in ((-0.35, -1.13), (-0.21, -1.18)):       # a pair of slippers
        with P.placed(at(s, y, 0.012, rot(0, 0, 14 if s > -0.3 else -4))):
            P.box((0, 0, 0), (0.09, 0.25, 0.02), "@plastic_blue", 0.008); P.grid(lambda u, v: ((u - 0.5) * 0.095, -0.07 + v * 0.06, 0.012 + 0.045 * math.sin(math.pi * u)), 4, 1, "@plastic_black", both=True)
    P.col((0, 0, 0.24), (1.6, 2.05, 0.48)); P.col((0, 0.98, 0.72), (1.6, 0.08, 0.5))


@piece("Altar_Wall", SMALL, pivot=WALL_BACK + ", mặt dưới kệ; đặt cao khoảng 1,7 m", note="Bàn thờ treo tường 0,95 x 0,42 m: bát hương, hai đèn đỏ (M_Env_GlowRed), đĩa quả, bình hoa, chén nước. Không ảnh chân dung, không chữ")
def _(P):
    P.box((0, -0.21, 0.02), (0.95, 0.42, 0.04), WH, 0.008, keep=True)
    P.box((0, -0.012, 0.32), (0.86, 0.022, 0.56), WV, 0.006, keep=True); P.box((0, -0.026, 0.33), (0.7, 0.01, 0.42), "#altar_cloth", keep=True)
    P.box((0, -0.03, 0.62), (0.92, 0.06, 0.05), WH, 0.012, keep=True)
    for s in (-1, 1):
        P.ring_surface([[V(s * 0.36 + t, -0.01, 0.0), V(s * 0.36 + t, -0.34, 0.0), V(s * 0.36 + t, -0.24, -0.06), V(s * 0.36 + t, -0.08, -0.1), V(s * 0.36 + t, -0.01, -0.26)] for t in (0.014, -0.014)], WV)
        P.cyl((s * 0.43, -0.39, 0.04), (s * 0.43, -0.39, 0.1), 0.012, "@gold", seg=6)
        P.lathe([(0.02, 0), (0.024, 0.012), (0.012, 0.03), (0.012, 0.06), (0.024, 0.07)], "@gold", (s * 0.35, -0.2, 0.04), 6)
        P.lathe([(0.02, 0), (0.028, 0.025), (0.022, 0.055), (0.004, 0.09)], "GlowRed", (s * 0.35, -0.2, 0.11), 8, keep=True)
        P.lathe([(0.03, 0), (0.042, 0.03), (0.02, 0.1), (0.03, 0.15), (0.026, 0.15)], "@ceramic_blue", (s * 0.25, -0.1, 0.04), 8)
        for i in range(5):
            a = i * 1.257; x, y = math.cos(a) * 0.055, math.sin(a) * 0.045
            P.tube([(s * 0.25, -0.1, 0.17), (s * 0.25 + x, -0.1 + y, 0.29 + 0.02 * (i % 3))], 0.0025, "@leaf_green", 3, keep=P.lod == 0)
            P.ball((s * 0.25 + x, -0.1 + y, 0.3 + 0.02 * (i % 3)), 0.022, ("@orange_fruit", "@banana")[i % 2], 5, 0.6, keep=P.lod < 2)
    P.box((0, -0.39, 0.1), (0.88, 0.012, 0.014), "@gold")
    P.grid(lambda u, v: (-0.45 + 0.9 * u, -0.424 - 0.004 * math.sin(u * 40), 0.035 - 0.12 * (1 - v)), 8, 1, "#altar_cloth", both=True)
    P.lathe([(0.04, 0), (0.05, 0.012), (0.072, 0.05), (0.075, 0.09), (0.066, 0.09), (0.062, 0.075)], "@ceramic_blue", (0, -0.17, 0.04), 12, keep=True)
    P.lathe([(0.062, 0), (0.03, 0.01), (0.002, 0.012)], "@ash", (0, -0.17, 0.112), 10)
    for i in range(6):
        a = i * 2.4; r = 0.012 + 0.003 * i
        P.cyl((r * math.cos(a), -0.17 + r * math.sin(a), 0.11), (r * 2.4 * math.cos(a), -0.17 + r * 2.4 * math.sin(a), 0.25 + 0.05 * (i % 3)), 0.0018, ("@shrine_red", "@bean")[i % 2], seg=3, keep=P.lod == 0)
    # Fruit plate: bananas, oranges, a mango.
    P.lathe([(0.05, 0), (0.06, 0.02), (0.1, 0.035), (0.095, 0.04), (0.05, 0.024)], "@ceramic_white", (0.14, -0.31, 0.04), 12)
    for x, y, z in ((-0.035, 0.03, 0.055), (0.035, 0.035, 0.055), (0.0, -0.03, 0.055), (0.0, 0.015, 0.105)):
        P.ball((0.14 + x, -0.31 + y, 0.04 + z), 0.034, "@orange_fruit", 6, keep=P.lod < 2)
    for i in range(4):
        P.tube([(-0.2 + i * 0.022, -0.27, 0.13), (-0.21 + i * 0.026, -0.31, 0.1), (-0.21 + i * 0.03, -0.35, 0.075), (-0.2 + i * 0.03, -0.385, 0.075)], 0.015, "@banana", 4)
    for i in range(3):
        P.lathe([(0.012, 0), (0.02, 0.028), (0.017, 0.028)], "@ceramic_white", (-0.045 + i * 0.045, -0.36, 0.04), 7)


@piece("Kitchen_Counter", BIG, True, swaps={"TileWhite": ["TileWhite", "FloorPattern"]}, note="Bệ bếp gạch men 2 x 0,6 x 0,8 m (thêm nồi), bếp ga đôi, rổ, chén úp, thớt; hai hộc bên dưới. Lưng sát tường")
def _(P):
    x, y, h = 1.0, 0.3, 0.8
    holes = [(-0.88, -0.1, 0.1, 0.66), (0.06, 0.88, 0.1, 0.66)]
    P.rects(-x, x, 0, h - 0.05, -y + 0.03, "TileWhite", holes, 0.42, "PlasterCement")
    for a, b, c, e in holes:
        P.quad([(a, -y + 0.45, c), (b, -y + 0.45, c), (b, -y + 0.45, e), (a, -y + 0.45, e)], "PlasterMossy")
    for s in (-1, 1):
        P.quad([(s * x, -s * (y - 0.03), 0), (s * x, s * (y - 0.03), 0), (s * x, s * (y - 0.03), h - 0.05), (s * x, -s * (y - 0.03), h - 0.05)], "TileWhite")
    P.box((0, 0, h - 0.025), (2.03, 0.6, 0.05), "TileWhite", 0.008, keep=True)
    # Lower bays: a curtain on a wire half drawn, and a bucket with pans in the other.
    P.tube([(-0.89, -0.262, 0.64), (-0.09, -0.262, 0.64)], 0.004, "@metal_iron", 4)
    P.grid(lambda u, v: (-0.87 + 0.5 * u, -0.265 + 0.016 * math.sin(u * 40), 0.12 + 0.52 * v), 18, 1, "#curtain", both=True)
    P.lathe([(0.13, 0), (0.17, 0.24), (0.18, 0.25), (0.16, 0.24), (0.12, 0.03)], "@plastic_green", (0.32, -0.05, 0.1), 12)
    P.lathe([(0.12, 0), (0.15, 0.02), (0.15, 0.17), (0.158, 0.175), (0.145, 0.17), (0.12, 0.03)], "@metal_aluminium", (0.66, -0.06, 0.1), 12)
    # Double gas stove.
    with P.placed(at(-0.42, -0.01, h)):
        P.box((0, 0, 0.055), (0.72, 0.4, 0.07), "@metal_stainless", 0.01, keep=True)
        for sx in (-1, 1):
            for sy in (-1, 1):
                P.box((sx * 0.31, sy * 0.16, 0.012), (0.03, 0.03, 0.024), "@rubber")
            P.cyl((sx * 0.18, 0.02, 0.088), (sx * 0.18, 0.02, 0.105), 0.055, "@metal_iron", 0.045, seg=12)
            P.lathe([(0.105, 0), (0.115, 0.004), (0.11, 0.006)], "@metal_black", (sx * 0.18, 0.02, 0.089), 14)
            for k in range(4):
                a = math.pi / 4 + k * math.pi / 2; c, s = math.cos(a), math.sin(a)
                P.tube([(sx * 0.18 + c * 0.115, 0.02 + s * 0.115, 0.09), (sx * 0.18 + c * 0.115, 0.02 + s * 0.115, 0.122), (sx * 0.18 + c * 0.045, 0.02 + s * 0.045, 0.122)], 0.006, "@metal_black", 4)
            P.cyl((sx * 0.18, -0.2, 0.052), (sx * 0.18, -0.225, 0.052), 0.024, "@plastic_black", 0.019, seg=10)
        # Pot with lid on the left, wok on the right.
        P.lathe([(0.1, 0), (0.115, 0.012), (0.118, 0.13), (0.124, 0.134)], "@metal_aluminium", (-0.18, 0.02, 0.128), 16, keep=True)
        P.lathe([(0.122, 0), (0.1, 0.022), (0.02, 0.034), (0.02, 0.05), (0.001, 0.054)], "@metal_aluminium", (-0.175, 0.024, 0.263), 14, rot(5, 0, 0))
        for s in (-1, 1):
            P.tube([(-0.18 + s * 0.115, 0.05, 0.23), (-0.18 + s * 0.155, 0.045, 0.235), (-0.18 + s * 0.155, -0.005, 0.235), (-0.18 + s * 0.115, -0.01, 0.23)], 0.006, "@metal_black", 4)
        P.lathe([(0.04, 0), (0.11, 0.03), (0.165, 0.08), (0.16, 0.08), (0.1, 0.035), (0.03, 0.008)], "@metal_black", (0.18, 0.02, 0.124), 16, keep=True)
        P.tube([(0.31, -0.06, 0.2), (0.46, -0.16, 0.23)], 0.012, "@wood_dark", 6, caps=True)
    P.tube([(-0.76, 0.16, h + 0.05), (-0.86, 0.2, h + 0.02), (-0.93, 0.12, h + 0.01), (-0.96, -0.28, h + 0.005), (-0.97, -0.31, h - 0.1), (-0.94, -0.29, 0.35), (-0.9, -0.28, 0.02)], 0.009, "@plastic_orange", 5)
    # Right half: board and knife, basket, upturned bowls, bottles, chopstick jar.
    P.cyl((0.24, -0.08, h), (0.24, -0.08, h + 0.035), 0.15, "@wood_light", seg=14, keep=True)
    P.box((0.24, -0.1, h + 0.045), (0.17, 0.055, 0.004), "@metal_iron", r=rot(0, 0, 24)); P.cyl((0.32, -0.065, h + 0.047), (0.42, -0.02, h + 0.047), 0.011, "@wood_dark", seg=6)
    basket(P, (0.58, 0.04, h), 0.18, 0.12, "@plastic_red")
    for k, (bx, by, bz) in enumerate(((0.52, 0.04, 0.05), (0.63, 0.0, 0.055), (0.6, 0.12, 0.05), (0.58, 0.05, 0.1))):
        P.lathe([(0.062, 0), (0.058, 0.02), (0.03, 0.048), (0.026, 0.056)], "@ceramic_white" if k % 2 else "@ceramic_blue", (bx, by, h + bz), 10, rot(8 * (k - 1), 6, 0))
    for i, (m, r, z) in enumerate((("@bean", 0.03, 0.2), ("@plastic_yellow", 0.034, 0.22), ("@plastic_red", 0.026, 0.17))):
        P.lathe([(r, 0), (r, z * 0.65), (r * 0.4, z * 0.82), (r * 0.4, z)], m, (0.82 + 0.06 * (i % 2), 0.2 - i * 0.075, h), 8)
    P.lathe([(0.035, 0), (0.04, 0.12), (0.034, 0.12)], "@plastic_green", (0.86, -0.12, h), 10)
    for i in range(4):
        P.cyl((0.86, -0.12, h + 0.02), (0.86 + 0.03 * math.cos(i * 1.7), -0.12 + 0.03 * math.sin(i * 1.7), h + 0.24), 0.0035, "@wood_light", seg=3, keep=P.lod == 0)
    P.col((0, 0, 0.4), (2.03, 0.6, 0.8))


@piece("Fridge_Small", BIG, True, note="Tủ lạnh nhỏ 0,55 x 0,58 x 1,3 m, cửa dưới hé 7 độ, chân ố gỉ; nóc để rổ và hộp giấy")
def _(P):
    P.box((0, 0.03, 0.665), (0.55, 0.52, 1.27), "@paint_white", 0.018, keep=True)
    P.box((0, 0.0, 0.03), (0.52, 0.5, 0.06), "@metal_black", keep=True)
    for z, h, a in ((0.095, 0.775, -7), (0.885, 0.41, 0)):
        with P.placed(at(-0.273, -0.232, z, rot(0, 0, a))):
            P.box((0.273, 0.0, h / 2), (0.546, 0.022, h - 0.01), "@rubber", keep=P.lod < 2)
            P.box((0.273, -0.034, h / 2), (0.55, 0.048, h), "@paint_white", 0.014, keep=True)
            zz = h - 0.16 if a else 0.14
            P.box((0.5, -0.075, zz), (0.024, 0.016, 0.2), "@metal_chrome", 0.005); [P.box((0.5, -0.063, zz + s * 0.085), (0.02, 0.02, 0.022), "@metal_chrome") for s in (-1, 1)]
            if not a:
                P.box((0.12, -0.061, 0.33), (0.11, 0.006, 0.022), "@metal_galvanised")
                P.quad([(0.2, -0.0595, 0.06), (0.29, -0.0595, 0.05), (0.3, -0.0595, 0.17), (0.21, -0.0595, 0.18)], "@paper"); P.ball((0.255, -0.062, 0.17), 0.011, "@plastic_red", 6)
    # Rust and grime at the foot.
    P.box((0, 0.03, 0.1), (0.556, 0.526, 0.13), "@metal_rust", keep=P.lod < 2)
    P.lathe([(0.09, 0), (0.13, 0.08), (0.135, 0.085), (0.125, 0.08), (0.085, 0.012)], "@plastic_blue", (-0.1, 0.03, 1.3), 14)
    P.box((0.15, 0.06, 1.35), (0.16, 0.22, 0.1), "@cardboard", 0.003, r=rot(0, 0, 9)); P.ball((-0.1, 0.03, 1.35), 0.05, "@mango", 8)
    P.tube([(0.2, 0.29, 0.25), (0.26, 0.3, 0.05), (0.36, 0.26, 0.012), (0.5, 0.29, 0.01)], 0.005, "@cable", 4)
    P.col((0, 0, 0.65), (0.55, 0.58, 1.3))


@piece("Sofa_Wood", BIG, True, note="Ghế salon gỗ dài 1,8 x 0,7 x 0,95 m, tựa nan, tay cong; một gối và một khăn vắt")
def _(P):
    for s in (-1, 1):
        x = s * 0.86
        P.box((x, -0.28, 0.31), (0.07, 0.07, 0.62), WV, 0.01, keep=True)
        P.box((x, 0.27, 0.47), (0.07, 0.07, 0.94), WV, 0.01, keep=True, r=rot(-5, 0, 0))
        P.ring_surface([[V(x + dx, y, z + dz) for dx, dz in ((-0.045, -0.02), (0.045, -0.02), (0.045, 0.02), (-0.045, 0.02))][::-1] for y, z in ((-0.37, 0.585), (-0.35, 0.625), (-0.22, 0.65), (0.0, 0.64), (0.26, 0.66))], WH)
        P.box((x, 0, 0.36), (0.04, 0.5, 0.09), WH, 0.006, keep=True)
        for i in range(3):
            P.box((x, -0.15 + i * 0.13, 0.52), (0.025, 0.035, 0.25), WV)
    P.box((0, -0.29, 0.35), (1.68, 0.05, 0.1), WH, 0.008, keep=True)
    for i in range(5):
        P.box((0, -0.27 + i * 0.118, 0.415 - 0.006 * i), (1.7, 0.105, 0.025), WH, 0.005, keep=True)
    with P.placed(at(0, 0.27, 0.42, rot(-10, 0, 0))):
        P.box((0, 0, 0.5), (1.72, 0.045, 0.1), WH, 0.02, keep=True); P.box((0, 0, 0.08), (1.7, 0.035, 0.07), WH, 0.006, keep=True)
        P.box((0, -0.005, 0.29), (0.42, 0.025, 0.36), WV, 0.01, keep=True); P.lathe([(0.12, 0), (0.115, 0.012), (0.07, 0.016)], WV, (0, -0.015, 0.29), 16, rot(90, 0, 0))
        for i in range(12):
            x = -0.78 + (i % 6) * 0.1 + (1.06 if i > 5 else 0)
            P.box((x, 0, 0.29), (0.045, 0.02, 0.38), WV, 0.004, keep=P.lod < 2)
        P.grid(lambda u, v: (0.42 + 0.36 * u, -0.035 - 0.012 * math.sin(u * 7), 0.1 + 0.47 * v), 5, 4, "#towel", both=True, thickness=0.006)
        P.grid(lambda u, v: (0.42 + 0.36 * u, -0.035 + 0.075 * v, 0.57 + 0.012 * math.sin(v * 3.14)), 5, 1, "@cloth_white"); P.grid(lambda u, v: (0.78 - 0.36 * u, 0.04 + 0.01 * math.sin(u * 6), 0.33 + 0.24 * v), 5, 1, "#towel", both=True)
    with P.placed(at(-0.6, 0.02, 0.56, rot(52, 6, 12))):
        cushion(P, (0.42, 0.34, 0.13), "#blouse")
    P.col((0, 0, 0.32), (1.8, 0.68, 0.64)); P.col((0, 0.3, 0.68), (1.8, 0.14, 0.52))


@piece("Table_Tea", SMALL, note="Bàn nước gỗ 1 x 0,5 x 0,42 m có bộ ấm chén, gạt tàn, tờ báo; đi cùng Sofa_Wood")
def _(P):
    P.box((0, 0, 0.405), (1.0, 0.5, 0.03), WH, 0.008, keep=True); P.box((0, 0, 0.355), (0.88, 0.4, 0.06), WH, keep=True); P.box((0, 0, 0.13), (0.9, 0.4, 0.02), WH, 0.004, keep=True)
    for sx in (-1, 1):
        for sy in (-1, 1):
            P.box((sx * 0.44, sy * 0.19, 0.2), (0.05, 0.05, 0.4), WV, 0.008, keep=True)
    P.lathe([(0.15, 0), (0.17, 0.012), (0.165, 0.014), (0.14, 0.006)], "@metal_stainless", (-0.12, 0.02, 0.42), 16)
    teapot(P, (-0.14, 0.06, 0.427), "@ceramic_blue")
    for i, (x, y) in enumerate(((-0.05, -0.05), (-0.13, -0.07), (-0.21, -0.03), (0.16, 0.12))):
        P.lathe([(0.014, 0), (0.026, 0.035), (0.022, 0.035)], "@ceramic_white", (x, y, 0.427 if i < 3 else 0.42), 9)
    P.lathe([(0.045, 0), (0.055, 0.03), (0.045, 0.03), (0.035, 0.01)], "@glass", (0.32, 0.1, 0.42), 12)
    P.grid(lambda u, v: (0.1 + 0.3 * u, -0.2 + 0.22 * v + 0.03 * u, 0.424 + 0.012 * abs(math.sin(u * 5))), 4, 2, "@paper", both=True)
    for i in range(3):
        P.box((-0.2, 0, 0.15 + i * 0.022), (0.3, 0.22, 0.02), ("@paper", "@cardboard", "@paper")[i], r=rot(0, 0, 8 * i))


@piece("Calendar_Wall", SMALL, pivot=WALL_BACK + ", đinh treo ở đỉnh; đặt cao 1,8 m", lods=2, note="Lịch tờ tự vẽ 0,3 x 0,45 m, tờ dưới cong mép")
def _(P):
    w, h = 0.3, 0.45
    P.ball((0, -0.008, 0), 0.008, "@metal_iron", 5); P.tube([(-0.06, -0.006, -0.05), (0, -0.006, 0), (0.06, -0.006, -0.05)], 0.002, "@cable", 3)
    P.box((0, -0.004, -0.05 - h / 2), (w + 0.02, 0.006, h + 0.02), "@cardboard", keep=True)
    P.box((0, -0.013, -0.05 - h * 0.65), (w - 0.01, 0.014, h * 0.65), "@paper", keep=True)
    P.grid(lambda u, v: ((u - 0.5) * w, -0.022 - 0.04 * max(0, 0.32 - v) * u * 2.2, -0.05 - h * (1 - v)), 5, 8, "#calendar", both=True)


@piece("Mirror_Small", SMALL, pivot=WALL_BACK + ", tâm gương; đặt cao 1,55 m", lods=2, note="Gương nhỏ khung nhựa 0,34 x 0,46 m có khay để lược; mặt gương kim loại bóng, ố viền, phản chiếu qua reflection probe")
def _(P):
    w, h = 0.17, 0.23
    for s in (-1, 1):
        P.box((s * w, -0.014, 0), (0.026, 0.028, 2 * h + 0.026), "@plastic_pink", 0.006, keep=True); P.box((0, -0.014, s * h), (2 * w, 0.028, 0.026), "@plastic_pink", 0.006, keep=True)
    front(P, "mirror", -w, w, -h, h, -0.012)
    P.box((0, -0.05, -h - 0.02), (0.36, 0.1, 0.014), "@plastic_pink", 0.004, keep=True); P.box((0, -0.098, -h - 0.004), (0.36, 0.006, 0.03), "@plastic_pink", keep=True)
    P.box((-0.06, -0.05, -h - 0.006), (0.15, 0.03, 0.005), "@plastic_green", r=rot(0, 0, 8))
    P.lathe([(0.026, 0), (0.03, 0.085), (0.026, 0.085)], "@plastic_blue", (0.11, -0.05, -h - 0.013), 9)
    for i, m in enumerate(("@plastic_red", "@plastic_white")):
        P.cyl((0.105 + 0.01 * i, -0.05, -h), (0.09 + 0.045 * i, -0.055, -h + 0.13), 0.004, m, seg=4)


@piece("Curtain_Door", SMALL, pivot="giữa lối thông, dưới đất; treo sau đà cửa 1,6 m", swaps={}, note="Rèm vải hoa cho cửa 1,6 x 2,4 m: một nửa buông, một nửa vén buộc. Không va chạm, chừa 0,2 m sát đất và lối đi giữa rộng khoảng 0,8 m")
def _(P):
    P.cyl((-0.8, 0, 2.3), (0.8, 0, 2.3), 0.012, "@metal_iron", seg=6, keep=True)
    def half(s, waist, foot, tie):
        def fn(u, v):
            t = 1 - v                                     # 0 at the rod, 1 at the hem
            k = 0.5 * (1 - math.cos(math.pi * min(1, t / tie)))
            wide = 0.74 + (waist - 0.74) * k if t < tie else waist + (foot - waist) * ((t - tie) / (1 - tie)) ** 0.7
            fold = 0.03 * (1.2 - 0.5 * k) * math.sin(u * 31) + 0.012 * math.sin(u * 17 + t * 4)
            x = -0.79 + wide * u if s < 0 else 0.79 - wide * (1 - u)
            return x, fold + 0.02 * t, 2.3 - 2.08 * t - 0.02 * math.sin(u * 9) * t
        P.grid(fn, 20, 7, "#curtain", both=True, thickness=0.003)
    half(-1, 0.46, 0.5, 0.95); half(1, 0.2, 0.32, 0.55)
    P.torus((0.68, 0.01, 2.3 - 2.08 * 0.55), 0.105, 0.012, "@cloth_red", "Z", 12, 5)
    for i in range(12):
        x = -0.76 + i * 0.062 + (0.84 if i > 5 else 0) * 1.0
        P.box((x if i < 6 else -0.76 + i * 0.062 + 0.8, 0, 2.295), (0.006, 0.03, 0.045), "@metal_galvanised", keep=P.lod == 0)


SOCKETS.update({"TV_CRT": [("Light", (-0.15, -0.45, 0.74))], "Altar_Wall": [("Light", (0, -0.32, 0.22))]})
