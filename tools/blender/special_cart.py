"""Bầu Sô's cart: base with arch, one wheel mesh (used four times), three loose speakers, each whole and broken.
Built at its true size, standing on the ground at the origin, shafts towards -Y (the way he walks). Used by special_boss.py."""
import json, math, os, random
import bpy
from mathutils import Matrix, Vector
import special_build as S
from special_build import Part, T, R, lathe, lib, kit

(WOOD, PIPE, CAB, FACE, RING, LEDR, CONE, SURR, CAP, HORN, BULB, DEAD, SUN, TRIMG, TIRE, SPOKE, CABLE, GEN, INNER, SPLINT, YFOAM, WEB, SKIRT, BACK) = range(1, 25)
WHEELS = [(sx * .93, y, .30) for sx in (1, -1) for y in (-.50, .50)]
WHEEL_R = .30
# name: width, depth, height, floor height, depth centre
SPK = {"A": (1.56, .84, .95, .665, -.14), "B": (1.24, .74, .78, 1.620, -.12), "C": (.98, .64, .62, 2.405, -.10)}
SHAFT = dict(x=.56, z=1.12, end=-2.42, boss=-2.05)
ARCH = Vector((0, .60, 2.86)); ARCH_R = 1.00
LODS = 3


def face_pt(x, z, y): return Vector((x, y, z))


def tile(p, rect, c, r, y, seg, mat, seed=0.0, hole=None):
    """Front board between a rectangle and a round hole; hole(k) scales the radius for a jagged one. Returns the hole edge."""
    x0, x1, z0, z1 = rect; cx, cz = c; ang = [2 * math.pi * k / seg for k in range(seg)]; outer = []
    for a in ang:
        dx, dz = math.cos(a), math.sin(a); t = min(((x1 - cx) if dx > 0 else (x0 - cx)) / dx if abs(dx) > 1e-6 else 9, ((z1 - cz) if dz > 0 else (z0 - cz)) / dz if abs(dz) > 1e-6 else 9); outer.append([cx + dx * t, cz + dz * t])
    for px, pz in ((x0, z0), (x0, z1), (x1, z0), (x1, z1)):
        k = min(range(seg), key=lambda i: abs((ang[i] - math.atan2(pz - cz, px - cx) + math.pi) % (2 * math.pi) - math.pi)); outer[k] = [px, pz]
    inner = []
    for k, a in enumerate(ang):
        q = r * (hole(k) if hole else 1); x, z = cx + math.cos(a) * q, cz + math.sin(a) * q; inner.append(face_pt(min(max(x, x0 + .015), x1 - .015), min(max(z, z0 + .015), z1 - .015), y))
    p.grid([[face_pt(a, b, y) for a, b in outer], inner], mat, closed=True, seed=seed); return inner


def driver(p, c, r, y, seg, lod, colour, depth=.34):
    """A loudspeaker in the hole: steel ring, light ring, rubber edge, yellow cone, dust cap."""
    C = Vector((c[0], y, c[1])); a = Vector((0, -1, 0))
    if lod < 2:
        lathe(p, C, a, [(r * 1.10, 0), (r * 1.10, .022), (r * 1.045, .030)], [RING, RING], seg); lathe(p, C, a, [(r * 1.045, .030), (r * .965, .030)], [LEDR], seg, colour); lathe(p, C, a, [(r * .965, .030), (r * .95, .006), (r * .89, .020), (r * .82, .004), (r * .58, -depth * r * .45), (r * .30, -depth * r)], [RING, SURR, SURR, CONE, CONE], seg)
        lathe(p, C, a, [(r * .30, -depth * r), (r * .22, -depth * r + .035 * r / .3), (.002, -depth * r + .055 * r / .3)], [CAP, CAP], seg)
    else:
        lathe(p, C, a, [(r * 1.10, .012), (r * 1.045, .024)], [RING], seg); lathe(p, C, a, [(r * 1.045, .024), (r * .95, .018)], [LEDR], seg, colour); lathe(p, C, a, [(r * .95, .018), (r * .82, .002)], [SURR], seg); lathe(p, C, a, [(r * .82, .002), (r * .30, -depth * r)], [CONE], seg); lathe(p, C, a, [(r * .30, -depth * r), (.002, -depth * r * .8)], [CAP], seg)


def horn(p, c, r, y, seg, lod, colour):
    C = Vector((c[0], y, c[1])); a = Vector((0, -1, 0))
    lathe(p, C, a, [(r * 1.12, 0), (r * 1.12, .02), (r * 1.02, .026)][(lod == 2):], [RING, RING], seg); lathe(p, C, a, [(r * 1.02, .026), (r * .92, .024)], [LEDR], seg, colour)
    lathe(p, C, a, [(r * .92, .024), (r * .55, -.05), (r * .26, -.13), (r * .22, -.20), (.002, -.20)][::(1, 1, 2)[lod]], [HORN] * 4, seg)


def bulbs_on(p, pts, axis, r, lod, dead=(), start=0, runs=5):
    seg = (6 if dead or len(pts) in (22, 18, 14) else 5, 4, 3)[lod]
    for i, c in enumerate(pts):
        if lod == 2 and i % 2: continue
        ax = Vector(axis(c) if callable(axis) else axis).normalized(); live = i not in dead; k = ((i + start) // runs) % 4 / 4
        p.disc(Vector(c) - ax * r * .2, ax, r * (1 if lod < 2 else 1.4), BULB if live else DEAD, seg, r * .8, r * .55 if live else -r * .3, k)


def frame_points(w, h, z0, y, n):
    """Points round the front of a box, evenly spaced."""
    a, b = w - .07, h - .07; L = 2 * (a + b); out = []
    for i in range(n):
        s = (i + .5) / n * L
        for ln, f in ((a, lambda t: (-a / 2 + t, h - .035)), (b, lambda t: (a / 2, h - .035 - t)), (a, lambda t: (a / 2 - t, .035)), (b, lambda t: (-a / 2, .035 + t))):
            if s <= ln: x, z = f(s); break
            s -= ln
        out.append(Vector((x, y, z0 + z)))
    return out


def tiles_of(key):
    w, d, h, z0, cy = SPK[key]; m = .068; x, a, b = w / 2 - m, z0 + m, z0 + h - m
    if key == "A": return [((-x, 0, a, b), (-x / 2, (a + b) / 2), .315, "cone"), ((0, x, a, b), (x / 2, (a + b) / 2), .315, "cone")]
    if key == "B":
        q = .26; mid = (a + b) / 2; hh = (b - a) / 2
        return [((-x, q - .02, a, b), ((-x + q - .02) / 2, mid), .285, "cone"), ((q - .02, x, mid, b), ((q - .02 + x) / 2, mid + hh / 2), .125, "horn"), ((q - .02, x, a, mid), ((q - .02 + x) / 2, a + hh / 2), .125, "horn")]
    return [((-x, 0, a, b), (-x / 2, (a + b) / 2), .180, "cone"), ((0, x, a, b), (x / 2, (a + b) / 2), .180, "cone")]


def speaker(key, lod):
    """Three groups: the cabinet, the whole front, the broken front with the inside."""
    w, d, h, z0, cy = SPK[key]; y = cy - d / 2; yb = cy + d / 2; seg = (20, 12, 8)[lod]; col = "ABC".index(key) / 4; box, front, hole = Part("c"), Part("c"), Part("c"); rng = random.Random(ord(key))
    m = .068; lip = .030
    box.box((0, cy + lip / 2, z0 + h / 2), (w, d - lip, h), CAB, drop="f")
    # a raised rim round the front carries the bulbs
    ro = [Vector((sx * w / 2, y, z0 + a)) for sx, a in ((-1, 0), (1, 0), (1, h), (-1, h))]; ri = [Vector((sx * (w / 2 - m), y, z0 + a)) for sx, a in ((-1, m), (1, m), (1, h - m), (-1, h - m))]
    box.grid([[v + Vector((0, lip, 0)) for v in ro], ro, ri, [v + Vector((0, lip, 0)) for v in ri]], TRIMG, closed=True); yf = y + lip
    if lod < 2:
        for sx in (1, -1):                                                                  # carrying handles, corner irons
            box.box((sx * (w / 2 + .006), cy, z0 + h * .62), (.012, .22, .10), SURR); box.tube([(sx * (w / 2 + .010), cy - .08, z0 + h * .62), (sx * (w / 2 + .034), cy - .06, z0 + h * .62), (sx * (w / 2 + .034), cy + .06, z0 + h * .62), (sx * (w / 2 + .010), cy + .08, z0 + h * .62)], .008, SPOKE, (5, 3)[lod])
            for a in (0, h):
                for yy in (yb,) if lod else (y + lip + .03, yb): box.box((sx * (w / 2 - .022), yy - .022 if yy == yb else yy, z0 + a + (.022 if a == 0 else -.022)), (.052, .052, .052), SPOKE)
        box.box((0, yb + .006, z0 + h * .3), (.26, .014, .16), GEN)                          # socket panel at the back
    n = dict(A=22, B=18, C=14)[key]; pts = frame_points(w, h, z0, y, n)
    bulbs_on(front, pts, (0, -1, 0), .021, lod, runs=2, start="ABC".index(key)); dead = {i for i in range(n) if rng.random() < .8}; bulbs_on(hole, pts, (0, -1, 0), .021, lod, dead=dead | ({0, 1} if lod == 2 else set()), runs=2, start="ABC".index(key))
    for rect, c, r, kind in tiles_of(key):
        k = seg if kind == "cone" else max(8, seg * 2 // 3); k = k // 2 * 2; tile(front, rect, c, r * 1.02, yf, k, FACE); (driver if kind == "cone" else horn)(front, c, r, yf, k, lod, col)
    # broken: one large hole across the main driver, the inside open, the next driver torn
    ts = tiles_of(key); big = 1 if key == "A" else 0
    for i, (rect, c, r, kind) in enumerate(ts):
        if i == big:
            jag = [rng.uniform(1.02, 1.42) if q % 2 else rng.uniform(.80, 1.10) for q in range(seg)]; edge = tile(hole, rect, c, r, yf, seg, FACE, .5, lambda q: jag[q]); back = [v + Vector((rng.uniform(-.012, .012), .024, rng.uniform(-.012, .012))) for v in edge]; hole.grid([edge, back], SPLINT, closed=True); hole.grid([back, [v + Vector((0, .002, 0)) + (v - Vector((c[0], v.y, c[1]))).normalized() * .05 for v in back]], SPLINT, closed=True)
            if lod < 2:
                for q in range((9, 4)[lod]):                                                # splinters bent outwards
                    e = edge[(q * seg // (9, 4)[lod] + 1) % seg]; o = (Vector((c[0], yf, c[1])) - e).normalized(); s = Vector((-o.z, 0, o.x)) * rng.uniform(.014, .030); tip = e + o * rng.uniform(.03, .12) + Vector((0, -rng.uniform(.03, .11), 0)); hole.add([e + s, e - s, tip, e + Vector((0, .016, 0))], [(1, 0, 2), (0, 3, 2), (3, 1, 2)], SPLINT, None, .3)
        elif kind == "cone":
            k = seg // 2 * 2; tile(hole, rect, c, r * 1.02, yf, k, FACE, .5); C = Vector((c[0], yf, c[1])); a = Vector((0, -1, 0)); lathe(hole, C, a, [(r * 1.10, 0), (r * 1.10, .022), (r * 1.045, .030), (r * .965, .030), (r * .95, .006), (r * .86, .010)][::(1, 1, 5)[lod]], [RING, RING, DEAD, RING, SURR] if lod < 2 else [RING], k)
            tear = [rng.uniform(.25, .55) if q % 3 else rng.uniform(.70, .80) for q in range(k)]                        # rags of the cone, some flapping out
            o = [C + Vector((math.cos(2 * math.pi * q / k) * r * .86, -.008, math.sin(2 * math.pi * q / k) * r * .86)) for q in range(k)]; i2 = [C + Vector((math.cos(2 * math.pi * q / k) * r * tear[q], (.10 if q % 4 else -.09) * (1 - tear[q]), math.sin(2 * math.pi * q / k) * r * tear[q])) for q in range(k)]; hole.grid([o, i2], CONE, closed=True, seed=.5); hole.grid([o, i2], CONE, closed=True, flip=True, seed=.5)
        else:
            k = max(8, seg * 2 // 3) // 2 * 2; tile(hole, rect, c, r * 1.02, yf, k, FACE, .5); horn(hole, c, r, yf, k, lod, .9)
    # the inside: bare boards, batting, a magnet hanging by its wires
    iw, ih = w / 2 - .02, h - .04; o = [Vector((sx * iw, yf + .004, z0 + a)) for sx, a in ((-1, .02), (1, .02), (1, ih + .02), (-1, ih + .02))]; hole.grid([o, [Vector((v.x, yb - .02, v.z)) for v in o]], INNER, closed=True, flip=False); b = [Vector((v.x, yb - .02, v.z)) for v in o]; hole.add(b, [(0, 1, 2, 3)], INNER)
    rect, c, r, _ = ts[big]; C = Vector((c[0] + .03, yf - .055, c[1] - r * .62)); ax = Vector((.35, -.8, -.5)).normalized(); s2 = (14, 8, 6)[lod]; mr = r * .36
    lathe(hole, C, ax, [(.002, -.085), (mr, -.085), (mr, -.035), (mr * .8, -.030), (mr * .8, .010), (mr * .45, .012), (mr * .40, .05), (.002, .05)][::(1, 1, 2)[lod]], [SPOKE] * 3 + [RING] * 4, s2)
    if lod < 2:
        for q in range((7, 4)[lod]):                                                        # rags of the cone still on the basket
            a = 2 * math.pi * q / (7, 4)[lod]; qm = ax.to_track_quat("Z", "Y").to_matrix(); f = lambda rr, aa, hh: C + qm @ Vector((rr * math.cos(aa), rr * math.sin(aa), hh)); v = [f(mr * .5, a, .03), f(mr * .5, a + .6, .03), f(r * rng.uniform(.6, .95), a + .35, .09)]; hole.add(v, [(0, 1, 2), (2, 1, 0)], CONE, None, .5)
        for q in range((4, 2)[lod]):
            st = Vector((c[0] + rng.uniform(-.1, .1), yb - .3, c[1] + r * rng.uniform(.2, .7))); hole.tube([st, Vector((st.x * .6 + C.x * .4, yf + .05, c[1] - r * .1)), C + Vector((rng.uniform(-.05, .05), -.01, .05))] if q < 2 else [st, Vector((c[0] + rng.uniform(-.2, .2), yf - .02, c[1] - r * .5)), Vector((c[0] + rng.uniform(-.25, .25), yf - .09, c[1] - r * rng.uniform(1.0, 1.5)))], .0065, CABLE, (4, 3)[lod], q / 4)
    n = (5, 3, 2)[lod]
    for q in range(n):                                                                      # yellow batting spilling out at the bottom
        a = -math.pi / 2 + (q - (n - 1) / 2) * .42; C2 = Vector((c[0] + math.cos(a) * r * 1.0, yf + .015, c[1] + math.sin(a) * r * .98)); rr = r * rng.uniform(.20, .32); s3 = (8, 5, 4)[lod]; lathe(hole, C2, (rng.uniform(-.3, .3), -1, -.5), [(rr * .8, -.09), (rr, -.01), (rr * .7, .05), (.003, .07)], [YFOAM] * 3, s3, q / 5, lambda j, kk: .018 * math.sin(kk * 2.3 + j + q))
    return dict(box=[box], front=[front], hole=[hole])


def base(lod):
    p = Part("c"); s6 = (6, 5, 3)[lod]; deck = .625
    n = (9, 9, 1)[lod]
    for i in range(n): w = 1.70 / n; p.box((-.85 + w * (i + .5), 0, deck + .015), (w - (.012 if lod < 2 else 0), 1.52, .032), WOOD, i / 9, drop="b")
    for x in (-.80, 0, .80): p.tube([(x, -.74, .585), (x, .74, .585)], .026, PIPE, s6)
    for yy in (-.74, .74): p.tube([(-.82, yy, .585), (.82, yy, .585)], .026, PIPE, s6)
    for yy in (-.50, .50):
        p.tube([(-.90, yy, .30), (.90, yy, .30)], .020, SPOKE, s6)
        for sx in (1, -1):
            p.box((sx * .80, yy, .44), (.030, .055, .29), PIPE)
            if lod < 2: p.tube([(sx * .80, yy - .20, .575), (sx * .80, yy, .30), (sx * .80, yy + .20, .575)], .014, PIPE, (6, 4)[lod])
    # scalloped fairground skirt with bulbs
    for side in range(4):
        L = 1.70 if side % 2 == 0 else 1.52; m = (8, 8, 4)[lod]; sub = (2, 2, 1)[lod]; at = [(lambda t: Vector((t, -.775, 0))), (lambda t: Vector((.862, t, 0))), (lambda t: Vector((-t, .775, 0))), (lambda t: Vector((-.862, -t, 0)))][side]; top, low = [], []
        for i in range(m * sub + 1):
            f = i / (m * sub); q = at(-L / 2 + L * f); top.append(q + Vector((0, 0, .630))); low.append(q + Vector((0, 0, .505 - .055 * abs(math.sin(math.pi * f * m)))))
        p.grid([low, top], SKIRT, seed=side / 4); p.grid([low, top], SKIRT, flip=True, seed=.9)
        if side < 2 or side == 3: bulbs_on(p, [at(-L / 2 + L * (i + .5) / m) + Vector((0, 0, .600)) for i in range(m)], [(0, -1, 0), (1, 0, 0), 0, (-1, 0, 0)][side], .020, lod, start=side * 3, runs=2)
    # shafts and the bar behind him
    sh = SHAFT
    for sx in (1, -1):
        p.tube([(sx * .62, -.30, .565), (sx * .62, -.76, .570), (sx * .61, -1.15, .70), (sx * .585, -1.52, .96), (sx * sh["x"], -1.85, sh["z"]), (sx * sh["x"], sh["end"], sh["z"])], .024, PIPE, s6); p.tube([(sx * sh["x"], sh["end"] + .015, sh["z"]), (sx * sh["x"], sh["end"] - .03, sh["z"])], .034, SURR, s6)
        if lod < 2: p.tube([(sx * sh["x"], sh["boss"] - .10, sh["z"]), (sx * sh["x"], sh["boss"] + .32, sh["z"])], .0275, SURR, s6)
    p.tube([(-.61, -1.17, .71), (.61, -1.17, .71)], .022, PIPE, s6)
    # arch: two posts, a half sun, a board with stars under it
    for sx in (1, -1):
        p.tube([(sx * .74, .66, .60), (sx * .74, .66, 3.05)], .030, PIPE, s6)
        if lod < 2: p.tube([(sx * .74, .66, 1.75), (sx * .66, .30, .66)], .018, PIPE, (6, 4)[lod])
    n = (32, 18, 10)[lod]; ang = [math.pi * i / n for i in range(n + 1)]
    def arc(r, dy, scal=0.0): return [ARCH + Vector((math.cos(a) * (r + scal * abs(math.sin(a * 8))), dy, math.sin(a) * (r + scal * abs(math.sin(a * 8))))) for a in ang]
    rim = .05 if lod < 2 else .03
    p.grid([arc(.30, -.012), arc(ARCH_R - .10, -.012)], SUN); p.grid([arc(ARCH_R - .10, -.012), arc(ARCH_R - .10, -.045), arc(ARCH_R, -.045, rim), arc(ARCH_R, .02, rim)], TRIMG); p.grid([arc(.30, .02), arc(ARCH_R, .02, rim)], BACK, flip=True)
    p.grid([arc(.004, -.05), arc(.22, -.045), arc(.30, -.012)], TRIMG)
    p.grid([[Vector((x, .588, z)) for x in (-1.0, 1.0)] for z in (2.62, 2.86)], SUN, seed=.5); p.grid([[Vector((x, .62, z)) for x in (-1.0, 1.0)] for z in (2.62, 2.86)], BACK, flip=True)
    m = (19, 19, 16)[lod]; bulbs_on(p, [ARCH + Vector((math.cos(math.pi * i / (m - 1)) * .955, -.047, math.sin(math.pi * i / (m - 1)) * .955)) for i in range(m)], (0, -1, 0), .030, lod, runs=3)
    if lod < 2: bulbs_on(p, [ARCH + Vector((math.cos(math.pi * i / 8) * .255, -.036, math.sin(math.pi * i / 8) * .255)) for i in range(9)], (0, -1, 0), .022, lod, runs=2); bulbs_on(p, [Vector((-.9 + 1.8 * i / 9, .585, 2.70)) for i in range(10)], (0, -1, 0), .022, lod, runs=1)
    # horn loudspeakers on the posts
    for sx in (1, -1):
        ax = Vector((sx * .75, -1, .06)).normalized(); c = Vector((sx * .80, .60, 2.36)); k = (18, 10, 7)[lod]
        lathe(p, c, ax, [(.002, -.10), (.075, -.09), (.075, .02), (.040, .05), (.060, .17), (.120, .29), (.225, .40), (.232, .405)][::(1, 1, 2)[lod]], [GEN, GEN, GEN, HORN, HORN, HORN, HORN], k); lathe(p, c, ax, [(.225, .40), (.115, .28), (.050, .16), (.002, .14)], [HORN] * 3, k, .5); p.box(c + Vector((-sx * .03, .05, -.02)), (.05, .08, .10), SPOKE)
    # strings of bulbs from the arch down to short masts at the front corners, then to the shafts
    if True:
        for sx in (1, -1):
            p.tube([(sx * .81, -.71, .60), (sx * .81, -.71, 1.98)], .018, PIPE, s6)
            for a, b, sag, cnt in ((Vector((sx * .93, .58, 2.88)), Vector((sx * .81, -.71, 1.97)), .20, 8), (Vector((sx * .81, -.71, 1.97)), Vector((sx * .565, -1.72, 1.07)), .10, 6)):
                q = (10, 6, 3)[lod]; line = lambda f: a.lerp(b, f) - Vector((0, 0, sag * 4 * f * (1 - f))); p.tube([line(i / q) for i in range(q + 1)], .0075, CABLE, 3); bulbs_on(p, [line((i + .5) / cnt) - Vector((0, 0, .022)) for i in range(cnt)], (sx * .8, -.5, -.35), .028, lod, start=cnt, runs=2)
    # generator, battery, a coil and the cable trailing behind
    p.box((-.10, .51, .85), (.80, .30, .40), GEN); p.box((.52, .52, .77), (.30, .26, .24), GEN, .5)
    if lod < 2:
        p.box((-.10, .675, .86), (.50, .04, .24), INNER); p.tube([(-.42, .52, 1.05), (-.42, .52, 1.10), (.22, .52, 1.10), (.22, .52, 1.05)], .012, SPOKE, (6, 4)[lod])
        q = (12, 8)[lod]
        for j in range(2): p.tube([Vector((.55 + .12 * math.cos(2 * math.pi * i / q), .50 + .10 * math.sin(2 * math.pi * i / q), .905 + .02 * j + .006 * math.sin(i * 1.7))) for i in range(q + 1)], .010, CABLE, (5, 3)[lod])
    for a, b, k in ((Vector((.30, .66, .84)), Vector((.05, .30, 1.0)), 0), (Vector((-.40, .66, .90)), Vector((.05, .28, 1.86)), 1), (Vector((.10, .66, .95)), Vector((.0, .24, 2.6)), 2)):
        q = (7, 4, 2)[lod]; p.tube([a.lerp(b, i / q) + Vector((.04 * math.sin(i * 1.3 + k), .10 * math.sin(math.pi * i / q), 0)) for i in range(q + 1)], .011, CABLE, (5, 4, 3)[lod], k / 4)
    p.tube([Vector(v) for v in ((-.45, .68, .75), (-.48, .86, .42), (-.44, .98, .08), (-.30, 1.20, .014), (-.42, 1.48, .013), (-.22, 1.72, .013))][::(1, 1, 2)[lod]], .012, CABLE, (5, 4, 3)[lod])
    return p


def wheel(lod):
    p = Part("c"); k = (18, 12, 8)[lod]; a = Vector((1, 0, 0)); O = Vector((0, 0, 0)); r = WHEEL_R
    if lod < 2:
        lathe(p, O, a, [(r - .055, -.036), (r - .018, -.040), (r, -.020), (r, .020), (r - .018, .040), (r - .055, .036)], [TIRE] * 5, k); lathe(p, O, a, [(r - .055, .036), (r - .075, .022), (r - .075, -.022), (r - .055, -.036)], [SPOKE] * 3, k)
        for i in range(6): t = 2 * math.pi * i / 6; d = Vector((0, math.cos(t), math.sin(t))); p.ribbon([d * .04, d * (r - .072)], Vector((0, -d.z, d.y)), .030, .014, SPOKE, i / 6)
        lathe(p, O, a, [(.002, -.052), (.036, -.050), (.050, -.030), (.050, .030), (.036, .050), (.002, .052)], [SPOKE] * 5, (8, 6)[lod], .5)
    else: lathe(p, O, a, [(.002, -.030), (r - .06, -.030), (r, -.030), (r, .030), (r - .06, .030), (.002, .030)], [SPOKE, TIRE, TIRE, TIRE, SPOKE], k)
    return p


def groups(lod):
    out = {"base": [base(lod)], "wheel": [wheel(lod)]}
    for key in SPK:
        for g, parts in speaker(key, lod).items(): out[f"{key}{g}"] = parts
    return out


SHIFT = {"wheel": Vector((3, 0, .30))}                                                      # keeps the wheel clear of the base while baking
FILES = {"Base": ("base",), "Wheel": ("wheel",), **{f"Speaker_{k}": (f"{k}box", f"{k}front") for k in SPK}, **{f"Speaker_{k}_Broken": (f"{k}box", f"{k}hole") for k in SPK}}


def origin(file):
    if file == "Wheel": return SHIFT["wheel"]
    if file == "Base": return Vector((0, 0, 0))
    k = file.split("_")[1]; return Vector((0, SPK[k][4], SPK[k][3]))


def bake():
    lib.reset_scene(); obs = {}
    for lod in range(LODS):
        for g, parts in groups(lod).items():
            for p in parts: p.m = [x / 2 for x in p.m]; o = p.object(f"{g}_{lod}"); obs[g, lod] = o
            if g in SHIFT: o.data.transform(T(SHIFT[g]))
    print("BAKED tris", {f"{g}{l}": lib.triangle_count(o.data) for (g, l), o in obs.items()}, flush=True)
    S.STRIP = 1.0; S.SAME = (BULB, DEAD); S.LOW = (PIPE, CABLE, BACK, INNER, TIRE, SPLINT, GEN); S.unwrap(obs, (1.0, .50, .28), .0012, True)
    def mates(o):
        g, l = o.name.rsplit("_", 1); return [obs[g[0] + "box", int(l)]] if g[1:] in ("front", "hole") else ()
    os.makedirs(S.WORK, exist_ok=True); S.passes("Cart", list(obs.values()), mates); bpy.ops.wm.save_as_mainfile(filepath=os.path.join(S.WORK, "Cart.blend"))


def hitch(u):
    """How the cart hangs on him: by the root for a steady ride; the grips say where the fists meet the shafts."""
    path = os.path.join(S.WORK, "Showman_grip.json"); g = json.load(open(path)); hand = Vector((.584, -.080, 1.039)); b = Vector(g["1"]["center"]) - hand; ax = Vector(g["1"]["axis"]); ax = ax if ax.y < 0 else -ax
    return dict(rule="gốc xe = gốc trùm - hướng tới x 2.05 m (mét thật); quay quanh gốc trùm khi rẽ", bossScale=1.35, rootOffset=u((0, -SHAFT["boss"], 0)), bones=dict(leftHand="Bip01 L Hand", rightHand="Bip01 R Hand", hips="Bip01 Pelvis"),
                gripFromLeftHand=u(b), gripFromRightHand=u((-b.x, b.y, b.z)), shaftAxisLeftHand=u(ax), shaftAxisRightHand=u((-ax.x, ax.y, ax.z)), note="độ lệch và trục tay tính trong tư thế nghỉ của thân, chưa nhân 1.35; nhân bindpose của xương để ra toạ độ xương")


def finish():
    folder = os.path.join(S.OUT, "Special_Showman"); os.makedirs(folder, exist_ok=True); rep, bad = {}, []; total = [0, 0, 0]; bpy.ops.wm.open_mainfile(filepath=os.path.join(S.WORK, "Cart.blend"))
    u = lambda p: [round(-p[0], 4) + 0.0, round(p[2], 4), round(-p[1], 4) + 0.0]; mat = bpy.data.materials.new("M_Special_Showman_Cart"); sizes = {}
    for file, gs in FILES.items():
        name = f"MS_Special_Showman_Cart_{file}"; obs = []
        for lod in range(LODS):
            bits = []
            for g in gs:
                q = bpy.data.objects[f"{g}_{lod}"]; me = q.data.copy()
                for a in ("P0", "N0", "ID"): me.attributes.remove(me.attributes[a])
                me.transform(T(-origin(file))); me.materials.clear(); me.materials.append(mat); o = bpy.data.objects.new("x", me); bpy.context.scene.collection.objects.link(o); bits.append(o)
            if len(bits) > 1: kit.only(*bits); bpy.ops.object.join()
            bits[0].name = bits[0].data.name = f"{name}_LOD{lod}"; obs.append(bits[0])
        S.export_static(os.path.join(folder, name + ".fbx"), obs); t = [lib.triangle_count(o.data) for o in obs]; lo, hi = lib.bounds([v.co for v in obs[0].data.vertices]); rep[name] = dict(lods=[dict(triangles=x) for x in t]); sizes[name] = (lo, hi)
        if not file.endswith("Broken"):
            for i in range(3): total[i] += t[i] * (4 if file == "Wheel" else 1)
        uv = [c for o in obs for q in o.data.uv_layers[0].data for c in q.uv]
        if min(uv) < -.001 or max(uv) > 1.001: bad.append(name + " UV ngoài 0..1")
        print("CHECK", name, t)
    for file in FILES:                                                                       # read back: size and place must hold
        name = f"MS_Special_Showman_Cart_{file}"; new = lib.import_model(os.path.join(folder, name + ".fbx")); bpy.context.view_layer.update(); o = next(o for o in new if o.name.split(".")[0].endswith("LOD0")); lo, hi = lib.bounds([o.matrix_world @ v.co for v in o.data.vertices])
        if max(abs(a - b) for a, b in zip([*lo, *hi], [*sizes[name][0], *sizes[name][1]])) > 1e-3: bad.append(name + " đọc lại lệch")
        for q in new: bpy.data.objects.remove(q)
    rep["layout"] = dict(axes="Unity, mét, gốc xe ở mặt đất giữa sàn; tới trước = +z", totalTriangles=total, wheelRadius=WHEEL_R, wheels=[u(w) for w in WHEELS], wheelAxis="x",
                         speakers={k: dict(position=u((0, SPK[k][4], SPK[k][3])), hitCenter=u((0, 0, SPK[k][2] / 2)), hitHalfExtents=[SPK[k][0] / 2, SPK[k][2] / 2, SPK[k][1] / 2]) for k in SPK},
                         speakerBreakOrder=["C", "B", "A"], effects=dict(cones={k: [u((c[0], SPK[k][4] - SPK[k][1] / 2 - .02, c[1])) for _, c, _, _ in tiles_of(k)] for k in SPK}, brokenHole={k: u((tiles_of(k)[1 if k == "A" else 0][1][0], SPK[k][4] - SPK[k][1] / 2 - .02, tiles_of(k)[1 if k == "A" else 0][1][1])) for k in SPK}, archTop=u(ARCH + Vector((0, 0, ARCH_R + .05))), generator=u((-.10, .51, 1.06)), cableEnd=u((-.22, 1.72, .02))),
                         hitch=hitch(u), grips=[u((sx * SHAFT["x"], SHAFT["boss"] + .1, SHAFT["z"])) for sx in (1, -1)], emissionColours=["ff2d6f", "18d8ff", "ffd21f", "46ff5a"])
    json.dump(rep, open(os.path.join(folder, "special_showman_cart.json"), "w", encoding="utf-8"), indent=1, ensure_ascii=False); print("CHECK Cart tổng", total, bad or "DAT")
    if total[0] > 10000: bad.append(f"tổng LOD0 {total[0]}")
    if bad: print("LOI", bad); raise SystemExit(1)


def place(broken="", at=T((0, 0, 0)), lod=0):
    """The whole cart in a preview scene."""
    folder = os.path.join(S.OUT, "Special_Showman"); m = S.shade("cart", folder, "Special_Showman_Cart", 5.0)
    def put(file, mw):
        old = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=os.path.join(folder, f"MS_Special_Showman_Cart_{file}.fbx"), use_anim=False)
        for o in set(bpy.data.objects) - old:
            o.hide_render = not o.name.split(".")[0].endswith(f"LOD{lod}"); o.data.materials.clear(); o.data.materials.append(m); o.matrix_world = at @ mw @ o.matrix_world
    put("Base", T((0, 0, 0)))
    for w in WHEELS: put("Wheel", T(w) @ R(w[0] * w[1] * 3, 4, "X"))
    for k in SPK: put(f"Speaker_{k}" + ("_Broken" if k in broken else ""), T(origin(f"Speaker_{k}")))


def preview(*which):
    folder = os.path.join(S.OUT, "Special_Showman"); sc, bg, cam = S.stage(); place(); place("AC", T((3.6, .9, 0)))
    if os.path.exists(os.path.join(folder, "MS_Special_Showman.fbx")):
        arm, _ = S.put(os.path.join(folder, "MS_Special_Showman.fbx"), folder, "Special_Showman", "haul", 0); arm.matrix_world = T((0, SHAFT["boss"], 0)) @ Matrix.Scale(1.35, 4) @ arm.matrix_world; bpy.context.view_layer.update()
        for s in "LR": print("CHECK hand", s, [round(c, 3) for c in arm.matrix_world @ arm.pose.bones[f"Bip01 {s} Hand"].tail], [round(c, 3) for c in arm.matrix_world @ arm.pose.bones[f"Bip01 {s} Hand"].head])
    bg.inputs[0].default_value = (.45, .55, .7, 1); bg.inputs[1].default_value = .22
    ls = [S.light("AREA", (-3.5, -5, 4.5), (0, -.5, 1.5), 650, 2.4, (1, .95, .88)), S.light("AREA", (5, 4, 4), (1.5, 0, 1.5), 420, 2, (.7, .82, 1))]
    if not which or "near" in which: S.shot(sc, cam, "Cart_near.png", (3.6, -7.6, 2.3), (1.45, -.3, 1.75), 38, 1500, 1000)
    if not which or "back" in which: S.shot(sc, cam, "Cart_back.png", (-4.6, 4.9, 2.6), (.3, -.4, 1.65), 42, 1300, 1000); S.shot(sc, cam, "Cart_broken.png", (2.7, -2.6, 2.3), (3.6, .5, 1.75), 46, 1000, 1000)
    if not which or "far" in which:
        for l in ls: bpy.data.objects.remove(l)
        bg.inputs[0].default_value = (.35, .5, .85, 1); bg.inputs[1].default_value = .10; S.light("SPOT", (.2, -42, 1.5), (0, 0, 1.6), 14000, spot=14); S.shot(sc, cam, "Cart_far.png", (0, -42, 1.65), (.9, 0, 1.8), 60, 1920, 1080, (320, 160))


CART = {"bake": bake, "finish": finish, "preview": preview}
