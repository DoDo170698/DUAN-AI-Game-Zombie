"""Bus-station pieces of the environment kit. Same rules as env_pieces.py and the atlas names of env_pieces_home.py."""
import math

from mathutils import Vector

from env_lib import V, at, rot
from env_pieces import METAL, SOCKETS, SK, piece, tin_sheet, wheel
from env_pieces_home import BIG, SMALL, WH, WV, cushion, front, panel_door


def bar(P, a, b, r=0.02, mat="@paint_grey", keep=True):
    P.cyl(a, b, r, mat, seg=8, keep=keep)


def suitcase(P, size, mat="#suitcase", trolley=True):
    """Standing on its wheels; wide face towards -Y."""
    x, y, z = size
    P.box((0, 0, z / 2 + 0.03), size, mat, 0.03, keep=True)
    P.box((0, 0, z / 2 + 0.03), (x + 0.006, 0.014, z + 0.006), "@plastic_black", 0.003, keep=P.lod < 2)
    for s in (-1, 1):
        P.cyl((s * (x / 2 - 0.05) - 0.012, y / 2 - 0.03, 0.025), (s * (x / 2 - 0.05) + 0.012, y / 2 - 0.03, 0.025), 0.025, "@rubber", seg=8)
    if trolley:
        P.tube([(-0.09, y / 2 - 0.02, z + 0.02), (-0.09, y / 2 - 0.02, z + 0.3), (0.09, y / 2 - 0.02, z + 0.3), (0.09, y / 2 - 0.02, z + 0.02)], 0.008, "@metal_aluminium", 5)
    P.tube([(-0.07, 0, z + 0.03), (-0.05, 0, z + 0.06), (0.05, 0, z + 0.06), (0.07, 0, z + 0.03)], 0.01, "@plastic_black", 5)


def plaid_bag(P, size, sag=0.03):
    """Woven plastic bag: soft box, zip and two handles."""
    x, y, z = size
    f = lambda k, s: [V(-x / 2 * s, -y / 2 * k, 0), V(x / 2 * s, -y / 2 * k, 0), V(x / 2 * s, y / 2 * k, 0), V(-x / 2 * s, y / 2 * k, 0)]
    rows = ((0.0, 0.96, 0.98), (0.25, 1.1, 1.02), (0.65, 1.05, 1.02), (0.92, 0.9, 0.98), (1.0, 0.7, 0.95))
    rings = []
    for t, k, s in rows:
        c = f(k, s); n = 4; ring = []
        for a, b in zip(c, c[1:] + c[:1]):
            for i in range(n):
                p = a.lerp(b, i / n); p.z = z * t - sag * math.sin(math.pi * i / n) * t + 0.01 * math.sin(i * 5 + t * 9); ring.append(p)
        rings.append(ring)
    P.ring_surface(rings, "#plaid")
    P.box((0, 0, z - 0.012), (x * 0.86, 0.02, 0.012), "@plastic_black")
    for s in (-1, 1):
        P.tube([(-x * 0.24, s * y * 0.42, z * 0.75), (-x * 0.2, s * y * 0.4, z * 1.05), (0, s * y * 0.3, z * 1.2), (x * 0.2, s * y * 0.4, z * 1.05), (x * 0.24, s * y * 0.42, z * 0.75)], 0.01, "@cloth_blue", 4)


def backpack(P):
    P.loft([(-0.17, 0, 0.21, 0.06, 0.17, 3), (-0.14, 0, 0.22, 0.095, 0.21, 3.4), (0, 0, 0.23, 0.115, 0.23, 3.4), (0.14, 0, 0.22, 0.095, 0.21, 3.4), (0.17, 0, 0.21, 0.06, 0.17, 3)], "@cloth_green", 14)
    P.box((0, -0.118, 0.15), (0.24, 0.06, 0.2), "@canvas", 0.025, keep=True)
    front(P, "backpack", -0.13, 0.13, 0.06, 0.40, -0.151 if False else -0.1505)
    for s in (-1, 1):
        P.tube([(s * 0.07, 0.09, 0.42), (s * 0.09, 0.17, 0.32), (s * 0.1, 0.16, 0.14), (s * 0.12, 0.09, 0.05)], 0.014, "@cloth_black", 4)
    P.tube([(-0.04, 0.02, 0.45), (0, 0.02, 0.5), (0.04, 0.02, 0.45)], 0.009, "@cloth_black", 4)


@piece("Bench_Waiting", BIG, True, swaps={"MetalBlue": METAL}, note="Dãy bốn ghế chờ tôn dập nối dài 2,2 x 0,6 x 0,85 m; một ghế đã mất tựa. Mặt ghế M_Env_MetalBlue")
def _(P):
    bar(P, (-1.08, 0.05, 0.36), (1.08, 0.05, 0.36), 0.028)
    for s in (-0.85, 0.85):
        P.box((s, 0.05, 0.2), (0.05, 0.05, 0.36), "@paint_grey", 0.006, keep=True)
        P.box((s, 0.04, 0.025), (0.06, 0.56, 0.04), "@paint_grey", 0.012, keep=True)
        for y in (-0.22, 0.3):
            P.cyl((s, y, 0), (s, y, 0.012), 0.035, "@rubber", seg=8)
    for i in range(4):
        x = -0.81 + i * 0.54
        P.box((x, 0.03, 0.37), (0.3, 0.2, 0.03), "@metal_iron", keep=P.lod < 2)
        def shell(u, v, x=x, gone=(i == 2)):
            t = v * (0.55 if gone else 1.0) * 0.98
            y = -0.25 + 0.42 * min(1, t / 0.5) + (0.13 * max(0, (t - 0.5) / 0.5))
            z = 0.42 - 0.02 * math.sin(math.pi * min(1, t / 0.5)) + max(0, (t - 0.45) / 0.55) ** 1.15 * 0.42 - (0.03 * (1 - t / 0.08) if t < 0.08 else 0)
            w = 0.24 * (1 - 0.35 * max(0, (t - 0.85) / 0.15) ** 2)
            return x + (2 * u - 1) * w, y - 0.03 * (2 * u - 1) ** 2 * (t > 0.5), z + 0.025 * (2 * u - 1) ** 2 * (t < 0.55)
        P.grid(shell, 6, 14, "MetalBlue", both=True, thickness=0.012)
    for x in (-1.08, 1.08):
        P.tube([(x, 0.12, 0.36), (x, 0.12, 0.6), (x, -0.16, 0.6), (x, -0.16, 0.4)], 0.013, "@metal_chrome", 5)
    P.grid(lambda u, v: (0.62 + 0.32 * u, -0.2 + 0.25 * v, 0.432 + 0.02 * abs(math.sin(u * 5))), 4, 2, "@paper", both=True)
    P.lathe([(0.03, 0), (0.038, 0.1), (0.034, 0.1)], "@plastic_white", (-0.3, 0.0, 0.41), 8, rot(0, 6, 0))
    P.col((0, 0, 0.21), (2.2, 0.58, 0.42)); P.col((0, 0.24, 0.62), (2.2, 0.14, 0.44))


@piece("Luggage_Set", SMALL, note="Hành lý bỏ lại, rải 2 x 1,4 m, cao 0,75 m: hai vali, balo, hai túi dứa sọc, quần áo vung ra. Không va chạm")
def _(P):
    with P.placed(at(-0.55, 0.28, 0, rot(0, 0, 12))):
        suitcase(P, (0.42, 0.26, 0.6))
    with P.placed(at(0.35, 0.38, 0, rot(0, 0, -9))):
        plaid_bag(P, (0.62, 0.36, 0.46))
    with P.placed(at(-0.08, 0.02, 0, rot(0, 0, 24))):
        backpack(P)
    with P.placed(at(0.84, 0.0, 0, rot(0, 0, 66))):
        plaid_bag(P, (0.5, 0.3, 0.34), 0.06)
    # A suitcase burst open on its back.
    with P.placed(at(-0.45, -0.42, 0, rot(0, 0, -16))):
        for x0, tilt in ((0, 0),):
            P.box((0, 0, 0.012), (0.6, 0.4, 0.024), "@cloth_black", keep=True)
            for s in (-1, 1):
                P.box((0, s * 0.2, 0.06), (0.62, 0.02, 0.12), "@paint_teal", 0.006, keep=True); P.box((s * 0.3, 0, 0.06), (0.02, 0.4, 0.12), "@paint_teal", 0.006, keep=True)
        with P.placed(at(0, 0.21, 0.12, rot(-112, 0, 0))):
            P.box((0, -0.2, 0.03), (0.62, 0.42, 0.05), "@paint_teal", 0.012, keep=True)
        for i, m in enumerate(("#shirt_stripe", "#jeans", "#blouse")):
            P.grid(lambda u, v: (-0.24 + 0.17 * i + 0.3 * (u - 0.5), 0.02 + 0.32 * (v - 0.5), 0.1 + 0.035 * i + 0.03 * math.sin(u * 7 + i) + 0.02 * math.sin(v * 9)), 5, 4, m, both=True, thickness=0.02)
    for x, y, a, m in ((0.18, -0.5, 30, "#shirt_check"), (0.62, -0.52, -20, "#jeans")):
        with P.placed(at(x, y, 0.012, rot(0, 0, a))):
            P.grid(lambda u, v: ((u - 0.5) * 0.42, (v - 0.5) * 0.34 + 0.05 * math.sin(u * 6), 0.03 * abs(math.sin(u * 8 + v * 5)) + 0.012 * math.sin(v * 11) ** 2), 7, 5, m, both=True)


@piece("Ticket_Booth", BIG, True, swaps={"MetalBlue": METAL}, note="Quầy vé tôn 2 x 1,5 x 2,5 m, cửa kính tối có khe đưa vé, bảng giờ chạy, giấy HẾT VÉ; mái đua tới 2 x 1,9 m. Cửa sau đóng")
def _(P):
    x, y, h = 1.0, 0.7, 2.3
    hole = [(-0.55, 0.55, 1.02, 1.82)]
    P.rects(-x, x, 0.08, h, -y, "MetalBlue", hole, 0.08, "@paint_grey")
    P.quad([(x, -y, 0.08), (x, y, 0.08), (x, y, h), (x, -y, h)], "MetalBlue"); P.quad([(-x, y, 0.08), (-x, -y, 0.08), (-x, -y, h), (-x, y, h)], "MetalBlue"); P.quad([(x, y, 0.08), (-x, y, 0.08), (-x, y, h), (x, y, h)], "MetalBlue")
    P.box((0, 0, 0.04), (2.06, 1.46, 0.08), "ConcreteRaw", 0.01, keep=True)
    P.quad([(-0.55, -y + 0.08, 1.02), (0.55, -y + 0.08, 1.02), (0.55, -y + 0.08, 1.82), (-0.55, -y + 0.08, 1.82)], "GlassDark")
    for i in range(7):
        P.cyl((-0.42 + i * 0.14, -y + 0.05, 1.16), (-0.42 + i * 0.14, -y + 0.05, 1.82), 0.007, "@metal_iron", seg=5, keep=P.lod < 2)
    P.box((0, -y + 0.05, 1.16), (1.1, 0.03, 0.03), "@paint_grey", keep=True)
    P.box((0, -y - 0.1, 1.0), (1.3, 0.34, 0.035), "@metal_stainless", 0.006, keep=True)
    for s in (-1, 1):
        P.box((s * 0.5, -y - 0.08, 0.9), (0.03, 0.2, 0.17), "@paint_grey", 0.004)
        P.box((s * (x - 0.02), -y - 0.012, 1.18), (0.06, 0.04, 2.2), "@paint_grey", 0.006, keep=True); P.box((s * (x - 0.02), y + 0.012, 1.18), (0.06, 0.04, 2.2), "@paint_grey", 0.006, keep=P.lod < 2)
    for k in range(1, 5):                      # pressed ribs below the counter
        P.box((-1 + k * 0.4, -y - 0.006, 0.48), (0.035, 0.018, 0.74), "MetalBlue", 0.006, keep=P.lod < 2)
    front(P, "ticket_sign", -0.62, 0.62, 1.88, 2.29, -y - 0.012); P.box((0, -y - 0.002, 2.085), (1.28, 0.018, 0.45), "@paint_grey", keep=True)
    m = at(0.2, -y + 0.072, 1.5, rot(0, 4, 0)); P.quad([m @ V(*p) for p in ((-0.2, 0, -0.1), (0.2, 0, -0.1), (0.2, 0, 0.1), (-0.2, 0, 0.1))], "#ticket_notice")
    # Timetable on the side that faces +X of Blender.
    with P.placed(at(x + 0.02, 0, 0, rot(0, 0, 90))):
        P.box((0, 0.004, 1.5), (1.16, 0.03, 0.62), "@paint_grey", keep=True); front(P, "timetable", -0.55, 0.55, 1.22, 1.78, -0.014)
    # Back door.
    with P.placed(at(0, y + 0.004, 0, rot(0, 0, 180))):
        P.box((0, 0, 1.1), (0.8, 0.03, 2.0), "@paint_grey", 0.008, keep=True); P.box((0.3, -0.03, 1.05), (0.03, 0.04, 0.12), "@metal_iron", 0.005)
        for i in range(5):
            P.box((0, -0.017, 1.75 + i * 0.04), (0.5, 0.012, 0.018), "@metal_black")
    # Roof: tin with a slight fall to the front, a tube on the counter side, junk on top.
    tin_sheet(P, lambda u, v: (-1.08 + 2.16 * u, -1.05 + 1.9 * v, 2.36 + 0.14 * v), 18, 3, "TinRust", width=2.16)
    P.quad([(-1.08, 0.85, 2.48), (1.08, 0.85, 2.48), (1.08, -1.05, 2.34), (-1.08, -1.05, 2.34)][::-1], "TinGrey") if False else None
    P.box((0, -1.04, 2.345), (2.14, 0.03, 0.06), "@paint_grey", keep=True); P.box((0, 0, 2.33), (1.98, 1.38, 0.06), "@paint_grey", keep=True)
    for s in (-1, 1):
        bar(P, (s * 0.95, -0.7, 2.05), (s * 0.95, -1.02, 2.33), 0.014)
        P.lathe([(0.1, 0), (0.1, 0.05), (0.06, 0.05)], "@rubber", (s * 0.5, 0.2, 2.47), 10)
    P.col((0, 0, 1.2), (2.06, 1.46, 2.4))


@piece("Shelter_Waiting", BIG, True, swaps={"TinGrey": ["TinGrey", "TinRust"], "MetalGreen": METAL}, note="Mái chờ khung sắt 6 x 2,2 m, cao 2,55 đến 2,9 m, lợp tôn, lưng có vách thấp. Va chạm: bốn cột và vách lưng; mái chỉ để nhìn. Ghế Bench_Waiting đặt riêng ở z = -0,3 m, x = ±1,5 m")
def _(P):
    top = lambda y: 2.72 - 0.12 * (y - 0.0) / 1.0
    for x in (-2.9, -0.97, 0.97, 2.9):
        P.box((x, 0.85, 1.3), (0.08, 0.08, 2.6), "@paint_green", 0.008, keep=True)
        P.box((x, 0.85, 0.01), (0.2, 0.2, 0.02), "@metal_iron", 0.004)
        P.box((x, 0.0, 2.68), (0.05, 2.1, 0.07), "@paint_green", keep=True, r=rot(-7, 0, 0))
        bar(P, (x, 0.83, 2.05), (x, 0.1, 2.64), 0.018, "@paint_green", keep=P.lod < 2)
    for x in (-2.9, 2.9):
        P.box((x, -0.85, 1.38), (0.07, 0.07, 2.76), "@paint_green", 0.008, keep=True); P.box((x, -0.85, 0.01), (0.2, 0.2, 0.02), "@metal_iron", 0.004)
    for y in (-0.95, -0.3, 0.35, 0.95):
        P.box((0, y, top(y) + 0.02), (6.0, 0.04, 0.05), "@metal_galvanised", keep=P.lod < 2)
    tin_sheet(P, lambda u, v: (-3.05 + 6.1 * u, -1.12 + 2.24 * v, top(-1.12 + 2.24 * v) + 0.06), 50, 2, "TinGrey", width=6.1)
    # Low back wall of painted steel, with one panel kicked in.
    for i in range(3):
        a = -2.86 + i * 1.93
        for s in (1, -1):
            pts = lambda z: [(a, 0.85, z), (a + 1.85, 0.85, z)]
            dent = (0.12 if i == 1 else 0.0)
            fn = lambda u, v: ((a + 1.85 * u) if s == 1 else (a + 1.85 * (1 - u)), 0.835 + (0.03 if s == -1 else 0) + dent * math.sin(math.pi * u) * math.sin(math.pi * v), 0.25 + 0.95 * v)
            P.grid(fn, 6 if dent else 1, 4 if dent else 1, "MetalGreen")
    bar(P, (-2.9, 0.85, 1.22), (2.9, 0.85, 1.22), 0.022, "@paint_green"); bar(P, (-2.9, 0.85, 0.23), (2.9, 0.85, 0.23), 0.022, "@paint_green")
    # Gutter with a downpipe, a timetable, a loose bulb.
    P.box((0, 1.12, top(1.12) + 0.0), (6.1, 0.08, 0.07), "@metal_galvanised", keep=True); bar(P, (2.98, 1.1, 0.1), (2.98, 1.1, 2.55), 0.03, "@plastic_white", keep=P.lod < 2)
    with P.placed(at(0, 0.79, 0)):
        P.box((0, 0.016, 1.78), (1.24, 0.03, 0.66), "@paint_grey", keep=True); front(P, "timetable", -0.58, 0.58, 1.49, 2.07, -0.002)
    P.tube([(0.5, 0.0, 2.72), (0.5, 0.0, 2.45)], 0.005, "@cable", 4); P.lathe([(0.001, -0.12), (0.03, -0.1), (0.04, -0.06), (0.02, 0)], "@lamp_off", (0.5, 0, 2.45), 8)
    for x in (-2.9, -0.97, 0.97, 2.9):
        P.col((x, 0.85, 1.3), (0.1, 0.1, 2.6))
    for x in (-2.9, 2.9):
        P.col((x, -0.85, 1.38), (0.09, 0.09, 2.76))
    P.col((0, 0.87, 0.62), (5.9, 0.14, 1.24))


@piece("Sandbag_Wall_2m", BIG, True, note="Tường bao cát 2 x 0,65 x 1,05 m, nối dài được; đủ cao để núp khi ngồi")
def _(P):
    rows = 7
    for r in range(rows):
        z = 0.075 + r * 0.145
        for d in (-1, 1) if r < 5 else (0,):
            n = 4
            for i in range(n):
                x = -0.75 + i * 0.5 + (0.12 if r % 2 else -0.12)
                j = lambda k: P.rng.uniform(-k, k)
                dx, dy, dz, a, s = j(.02), j(.02), j(.006), j(5), P.rng.uniform(0.94, 1.05)
                x = max(-0.76, min(0.76, x + dx))
                if r == rows - 1 and i in (0, 3):
                    continue
                with P.placed(at(x, d * (0.17 - 0.006 * r) + dy, z + dz, rot(j(4), j(3), a))):
                    e, m = 0.265 * s, "@sack" if (i + r) % 5 else "@canvas"
                    if P.lod == 2:
                        P.box((0, 0, 0), (2 * e, 0.3, 0.15), m, keep=True); continue
                    if P.lod == 1:
                        P.loft([(-e, 0, 0, 0.11, 0.035, 2.4), (0, 0, 0.004, 0.17, 0.09, 2.8), (e, 0, 0, 0.11, 0.035, 2.4)], m, 8); continue
                    P.loft([(-e, 0, 0, 0.1, 0.02, 2.4), (-e * 0.82, 0, 0, 0.145, 0.066, 2.6), (0, 0, 0.004, 0.16, 0.085, 2.8), (e * 0.82, 0, 0, 0.145, 0.066, 2.6), (e, 0, 0, 0.1, 0.02, 2.4)], m, 8)
    with P.placed(at(0.55, -0.42, 0.07, rot(3, 0, 40))):
        P.loft([(-0.26, 0, 0, 0.1, 0.015, 2.4), (-0.2, 0, 0, 0.15, 0.06, 2.6), (0.2, 0, 0, 0.13, 0.04, 2.6), (0.26, 0, -0.03, 0.09, 0.01, 2.4)], "@sack", 8)
    P.col((0, 0, 0.44), (2.0, 0.66, 0.88)); P.col((0, 0, 0.95), (1.2, 0.36, 0.2))


@piece("Floodlight_Tripod", BIG, True, note="Đèn pha công trường hai đầu trên chân ba, cao 2,15 m, chân xòe bán kính 0,6 m. Mặt đèn là M_Env_GlowFlood; đổi khe này sang M_Env_Swatch khi mất điện. Va chạm chỉ ở trụ giữa")
def _(P):
    bar(P, (0, 0, 0.35), (0, 0, 1.35), 0.022, "@paint_yellow"); bar(P, (0, 0, 1.3), (0, 0, 1.95), 0.015, "@metal_chrome")
    P.lathe([(0.032, 1.28), (0.034, 1.36)], "@plastic_black", seg=8); P.lathe([(0.036, 0.82), (0.036, 0.9)], "@plastic_black", seg=8)
    for k in range(3):
        a = math.radians(90 + 120 * k); c, s = math.cos(a), math.sin(a)
        bar(P, (c * 0.03, s * 0.03, 0.86), (c * 0.6, s * 0.6, 0.02), 0.014, "@paint_yellow"); bar(P, (0, 0, 0.42), (c * 0.33, s * 0.33, 0.43), 0.009, "@metal_iron", keep=P.lod < 2)
        P.ball((c * 0.6, s * 0.6, 0.02), 0.024, "@rubber", 6)
    P.box((0, 0, 1.95), (0.72, 0.035, 0.035), "@paint_yellow", 0.004, keep=True)
    for s, yaw, tilt in ((-1, 10, 16), (1, -14, 22)):
        with P.placed(at(s * 0.23, 0, 2.06, rot(0, 0, yaw) @ rot(tilt, 0, 0))):
            P.box((0, 0, 0), (0.34, 0.07, 0.25), "@paint_yellow", 0.012, keep=True)
            for i in range(7):
                P.box((-0.132 + i * 0.044, 0.055, 0), (0.008, 0.05, 0.21), "@metal_aluminium", keep=P.lod == 0)
            P.box((0, -0.042, 0), (0.33, 0.018, 0.24), "@metal_black", 0.004, keep=True)
            P.box((0, -0.05, 0), (0.29, 0.008, 0.2), "GlowFlood", keep=True)
            for i in range(3):
                P.cyl((-0.15, -0.07, -0.06 + i * 0.06), (0.15, -0.07, -0.06 + i * 0.06), 0.003, "@metal_black", seg=3, keep=P.lod == 0)
            for q in (-1, 1):
                P.box((q * 0.182, 0, -0.045), (0.008, 0.03, 0.16), "@metal_iron", keep=P.lod < 2)
    P.tube([(0, 0.03, 1.93), (0.04, 0.05, 1.5), (0.03, 0.06, 0.9), (0.06, 0.12, 0.25), (0.16, 0.35, 0.01), (0.5, 0.52, 0.01), (0.9, 0.45, 0.01)], 0.007, "@cable", 5)
    P.col((0, 0, 1.0), (0.3, 0.3, 2.0))


@piece("Generator_Portable", BIG, True, note="Máy phát điện xách tay 0,75 x 0,55 x 0,6 m, khung ống, không nhãn; đi cùng Floodlight_Tripod")
def _(P):
    for y in (-0.25, 0.25):
        P.tube([(-0.36, y, 0.06), (-0.36, y, 0.52), (-0.31, y, 0.57), (0.31, y, 0.57), (0.36, y, 0.52), (0.36, y, 0.06), (0.31, y, 0.03), (-0.31, y, 0.03)], 0.016, "@paint_red", 7, closed=True, keep=True)
    for x, z in ((-0.33, 0.55), (0.33, 0.55), (-0.33, 0.04), (0.33, 0.04)):
        bar(P, (x, -0.25, z), (x, 0.25, z), 0.014, "@paint_red")
    P.box((0, 0, 0.475), (0.56, 0.4, 0.15), "@paint_red", 0.035, keep=True); P.lathe([(0.035, 0), (0.035, 0.025), (0.02, 0.03)], "@plastic_black", (0.12, 0, 0.55), 10)
    P.cyl((-0.02, 0, 0.23), (0.3, 0, 0.23), 0.15, "@metal_aluminium", 0.135, seg=14, keep=True); P.cyl((0.3, 0, 0.23), (0.335, 0, 0.23), 0.1, "@metal_black", seg=12)
    P.box((-0.17, 0.02, 0.22), (0.26, 0.3, 0.3), "@metal_iron", 0.02, keep=True)
    for i in range(5):
        P.box((-0.17, 0.02, 0.17 + i * 0.045), (0.29, 0.33, 0.01), "@metal_aluminium", keep=P.lod == 0)
    P.cyl((-0.31, -0.13, 0.33), (-0.31, 0.15, 0.33), 0.06, "@metal_rust", seg=10); P.cyl((-0.315, 0, 0.2), (-0.35, 0, 0.2), 0.09, "@metal_black", seg=12); P.box((-0.352, 0.03, 0.27), (0.02, 0.09, 0.025), "@plastic_black", 0.006)
    P.box((0.1, -0.235, 0.24), (0.36, 0.05, 0.22), "@metal_black", 0.01, keep=True)
    for i in range(2):
        P.cyl((0.04 + i * 0.11, -0.258, 0.22), (0.04 + i * 0.11, -0.272, 0.22), 0.033, "@plastic_white", seg=10)
    P.box((0.22, -0.262, 0.3), (0.05, 0.014, 0.03), "@plastic_red", 0.003); P.lathe([(0.026, 0), (0.024, 0.006)], "@ceramic_white", (-0.03, -0.26, 0.305), 10, rot(90, 0, 0)); P.box((0.1, -0.263, 0.305), (0.02, 0.01, 0.012), "GlowSodium", keep=P.lod == 0)
    for x in (-0.28, 0.28):
        for y in (-0.25, 0.25):
            P.cyl((x, y, 0), (x, y, 0.025), 0.025, "@rubber", seg=6)
    P.tube([(0.15, -0.28, 0.22), (0.2, -0.36, 0.1), (0.35, -0.42, 0.01), (0.62, -0.3, 0.01), (0.8, -0.38, 0.01)], 0.008, "@cable", 5)
    P.col((0, 0, 0.29), (0.76, 0.56, 0.58))


def garment(P, x, z, mat, kind, y=0.0, sway=0.0):
    """Hung over the line at height z. Outlines are real, so no alpha is needed."""
    def panel(x0, x1, top, bottom, flare=0.0):
        ph = P.rng.uniform(0, 6)
        P.grid(lambda u, v: (x + (x0 + (x1 - x0) * u) * (1 + flare * (1 - v)) + sway * (1 - v), y + 0.03 * (1 - v) * math.sin(u * 7 + ph) + 0.05 * sway * (1 - v), top + (bottom - top) * (1 - v) - 0.012 * math.sin(u * 3.14)), 6, 4, mat, both=True, thickness=0.006)
    if kind == "shirt":
        panel(-0.23, 0.23, z, z - 0.66, 0.06)
        for s in (-1, 1):
            a = [V(x + s * 0.23, y, z - 0.005), V(x + s * 0.42, y + 0.02, z - 0.2), V(x + s * 0.33, y + 0.02, z - 0.27), V(x + s * 0.23, y, z - 0.2)]
            P.quad(a if s < 0 else a[::-1], mat); P.quad(a[::-1] if s < 0 else a, mat)
    elif kind == "trousers":
        panel(-0.2, 0.2, z, z - 0.28)
        panel(-0.2, -0.012, z - 0.28, z - 0.98, 0.05); panel(0.012, 0.2, z - 0.28, z - 0.98, 0.05)
    else:
        w, h = kind
        panel(-w / 2, w / 2, z, z - h); panel(-w / 2, w / 2, z, z - h * 0.35)


@piece("Clothesline", SMALL, note="Dây phơi 3 m giữa hai cọc sắt cao 1,95 m, có áo, quần, khăn, ga. Vải nhìn được hai mặt; không va chạm")
def _(P):
    for s in (-1, 1):
        bar(P, (s * 1.5, 0, 0), (s * 1.52, 0, 1.95), 0.02, "@metal_iron"); bar(P, (s * 1.52, -0.25, 1.92), (s * 1.52, 0.25, 1.92), 0.014, "@metal_iron")
        P.lathe([(0.17, 0), (0.16, 0.12), (0.03, 0.14)], "@concrete", (s * 1.5, 0, 0), 9)
    sag = lambda x: 1.92 - 0.11 * (1 - (x / 1.5) ** 2)
    for y in (-0.2, 0.2):
        P.tube([(x / 4 * 1.5, y, sag(x / 4 * 1.5)) for x in range(-4, 5)], 0.004, "@plastic_blue", 4, keep=True)
    for x, m, k, y in ((-1.1, "#shirt_stripe", "shirt", -0.2), (-0.35, "#jeans", "trousers", -0.2), (0.28, "#blouse", "shirt", -0.2), (1.02, "#towel", (0.5, 0.75), -0.2),
                       (-0.75, "#curtain", (0.95, 1.35), 0.2), (0.35, "@cloth_blue", "trousers", 0.2), (1.02, "#shirt_check", "shirt", 0.2)):
        garment(P, x, sag(x) - 0.004, m, k, y, P.rng.uniform(-0.04, 0.06))
        for q in (-0.13, 0.13):
            P.box((x + q, y, sag(x) + 0.005), (0.012, 0.022, 0.05), ("@plastic_red", "@plastic_yellow")[q > 0], keep=P.lod == 0)


@piece("Barricade_Furniture", BIG, True, note="Chướng ngại 3,2 x 1,2 x 1,75 m dựng từ tủ đổ, bàn lật, ghế, xe đẩy hàng, ván đóng ngang; hai mặt nhìn được. Va chạm hai khối: cao 1,2 m, phần tủ cao 1,7 m")
def _(P):
    # Wardrobe on its side, doors towards -Y.
    with P.placed(at(-0.72, 0.12, 0, rot(0, 0, 4))):
        P.box((0, 0, 0.42), (1.7, 0.52, 0.8), WH, 0.008, keep=True)
        for z in (0.23, 0.61):
            P.box((-0.02, -0.268, z), (1.56, 0.022, 0.35), WH, 0.006, keep=True); P.box((-0.02, -0.282, z), (1.36, 0.012, 0.2), WH, 0.008, keep=P.lod < 2)
        P.ball((0.62, -0.29, 0.42), 0.014, "@metal_brass", 6)
    # Table standing on its edge on top, top towards -Y; legs point back.
    with P.placed(at(-0.86, -0.02, 0.83, rot(-9, 5, -3))):
        P.box((0, 0, 0.36), (1.3, 0.035, 0.72), "@plywood", 0.006, keep=True); P.box((0, 0.05, 0.36), (1.15, 0.07, 0.6), "@wood_dark", keep=P.lod < 2)
        for x in (-0.55, 0.55):
            for z in (0.08, 0.64):
                P.box((x, 0.33, z), (0.05, 0.62, 0.05), "@wood_dark", keep=True)
    # Goods trolley pushed into the gap, loaded.
    with P.placed(at(0.86, 0.05, 0, rot(0, 0, -11))):
        P.box((0, 0, 0.24), (1.15, 0.68, 0.05), "@paint_blue", 0.008, keep=True)
        for sx in (-1, 1):
            for sy in (-1, 1):
                P.cyl((sx * 0.45, sy * 0.27 - 0.02, 0.1), (sx * 0.45, sy * 0.27 + 0.02, 0.1), 0.1, "@rubber", seg=10, keep=True)
        P.tube([(0.56, -0.3, 0.26), (0.6, -0.3, 1.05), (0.6, 0.3, 1.05), (0.56, 0.3, 0.26)], 0.017, "@paint_blue", 6, keep=True)
        P.box((-0.2, 0.02, 0.5), (0.62, 0.55, 0.46), "WoodPlank", 0.006, keep=True); P.box((0.33, 0.04, 0.45), (0.4, 0.5, 0.36), "@cardboard", 0.006, keep=True, r=rot(0, 0, 7))
        with P.placed(at(0.28, 0.02, 0.72, rot(5, -4, 80))):
            cushion(P, (0.62, 0.42, 0.2), "@sack", 12, 2.8)
        with P.placed(at(-0.2, 0.0, 0.83, rot(-4, 6, 8))):
            cushion(P, (0.66, 0.44, 0.2), "@sack", 12, 2.8)
    # Kitchen chairs thrown on.
    def chair(P):
        for x in (-0.19, 0.19):
            P.box((x, -0.18, 0.22), (0.035, 0.035, 0.44), WV, keep=True); P.box((x, 0.18, 0.45), (0.035, 0.035, 0.9), WV, keep=True); P.box((x, 0, 0.2), (0.02, 0.34, 0.03), WH)
        P.box((0, 0, 0.45), (0.44, 0.42, 0.03), WH, 0.006, keep=True)
        for z in (0.62, 0.74, 0.86):
            P.box((0, 0.18, z), (0.36, 0.02, 0.06), WH, keep=P.lod < 2)
    with P.placed(at(0.12, 0.05, 1.02, rot(150, 18, 25))):
        chair(P)
    with P.placed(at(0.62, -0.48, 0.05, rot(-78, 0, 24)) @ at(0, 0, -0.1)):
        chair(P)
    # Planks nailed across the front, a corrugated sheet behind, a cardboard plea for help.
    for x, z, a, ln in ((0.1, 0.72, 9, 2.7), (-0.1, 0.98, -7, 2.5), (0.5, 0.4, 4, 1.7)):
        P.box((x, -0.42 + 0.02 * a / 9, z), (ln, 0.028, 0.15), "WoodPlank", 0.004, keep=True, r=rot(0, a, 0))
    with P.placed(at(0.2, 0.52, 0.02, rot(-7, 0, 0))):
        tin_sheet(P, lambda u, v: (1.1 - 2.2 * u, 0.0, 1.25 * v), 20, 1, "TinRust", width=2.2); P.quad([(-1.1, -0.02, 0), (1.1, -0.02, 0), (1.1, -0.02, 1.25), (-1.1, -0.02, 1.25)], "TinGrey")
    m = at(-0.75, -0.47, 0.72, rot(0, -5, 0)); q = [m @ V(*p) for p in ((-0.32, 0, -0.16), (0.32, 0, -0.16), (0.32, 0, 0.16), (-0.32, 0, 0.16))]
    P.quad(q, "#card_notice"); P.box((-0.75, -0.459, 0.72), (0.64, 0.012, 0.32), "@cardboard", r=rot(0, -5, 0))
    P.col((0, 0, 0.6), (3.1, 1.0, 1.2)); P.col((-0.8, 0.05, 1.35), (1.4, 0.7, 0.5))


SOCKETS.update({"Floodlight_Tripod": [("Light", (0, -0.15, 2.06))], "Shelter_Waiting": [("Light", (0.5, 0, 2.3))]})
