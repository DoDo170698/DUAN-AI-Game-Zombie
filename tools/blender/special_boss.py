"""The boss Bầu Sô with his cart, and the warden Ông Gác (docs/team/roguelite-run/04-game-design.md 6.2, 6.5).
Same steps as special_build.py:   ... --python tools/blender/special_boss.py -- bake|finish|preview Showman|Guard|Cart
Bodies are built at the size of the other zombies; the game scales Bầu Sô by 1.35. The cart is built at its true size."""
import json, math, os, random, sys
import bpy, bmesh
import numpy as np
from mathutils import Matrix, Vector

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import special_build as S  # noqa: E402
from special_build import Part, T, R, lathe, body_tree, lib, hw, kit  # noqa: E402

GLASS, FRAME, PLASTIC, FOAM, SATIN, BULB, GOLD, FRINGE, TAIL, WEB, CABLE, HAT, BAND, METAL = range(2, 16)
SHOULDER = "Bip01 L Clavicle", "Bip01 R Clavicle"
BOSS_SCALE = 1.35


def curl(bm, dl, group, side, start=.086, radius=.024, share=1.0, body=None):
    """Closes the flat hand of the source body around a bar. side +1 left, -1 right."""
    w = Vector((.584, -.080, 1.039)); d = Vector((.519, -.250, -.818)).normalized(); n = Vector((-.798, .203, -.568)); n = (n - d * n.dot(d)).normalized()
    flip = lambda v: Vector((v.x * side, v.y, v.z))
    verts = [(v, v[dl].get(group, 0)) for v in bm.verts if v[dl].get(group, 0) > .3 and v.co.x * side > .5]
    hs = sorted((flip(v.co) - w).dot(n) for v, _ in verts if (flip(v.co) - w).dot(d) > .05); h0 = hs[len(hs) // 2] if hs else 0
    for v, k in verts:
        p = flip(v.co) - w; s, h = p.dot(d), p.dot(n) - h0
        if s <= start: continue
        a = min((s - start) / radius * share, 3.9); r = max(radius - h, .004); q = p + d * (start + r * math.sin(a) - s) + n * (radius - r * math.cos(a) - h); v.co = flip(w + q)
    return dict(center=flip(w + d * start + n * (h0 + radius)), axis=flip(d.cross(n)).normalized())


def open_mesh(head, ob):
    bm = bmesh.new(); bm.from_mesh(ob.data); bm.transform(ob.matrix_world); return bm, bm.verts.layers.deform.active, {g.name[6:]: g.index for g in ob.vertex_groups}


def close_mesh(ob, bm):
    bm.transform(ob.matrix_world.inverted()); bm.to_mesh(ob.data); bm.free(); ob.data.update()


GRIP = {}


def bauso_edit(head, ob, lod):
    bm, dl, g = open_mesh(head, ob); trunk = [g[n] for n in ("Pelvis", "Spine", "Spine1", "Spine2")]
    for v in bm.verts:
        c = v.co; w = sum(v[dl].get(i, 0) for i in trunk)
        if w > .05 and c.z > .8:
            f = math.exp(-((c.z - 1.07) / .16) ** 2) * w                      # the belly
            front = max(0, min(1, (.04 - c.y) / .16)); c.y -= .085 * f * front * max(0, 1 - (c.x / .26) ** 2); c.x *= 1 + .14 * f; c.y += .02 * f * (1 - front)
    for s in (1, -1):
        k = curl(bm, dl, g["L Hand" if s > 0 else "R Hand"], s)
        if lod == 0: GRIP[s] = k
    close_mesh(ob, bm)


def surface(tree, x, z, front=True, gap=.0):
    s = -1 if front else 1; hit = tree.ray_cast(Vector((x, s * .6, z)), Vector((0, -s, 0)), .9)[0]
    return Vector((x, (hit.y if hit else s * .13) + s * gap, z))


def bulb(p, c, axis, r, seg, lod, seed=0.0):
    axis = Vector(axis).normalized(); r *= .62
    if lod == 0: lathe(p, Vector(c), axis, [(r * .7, -r * .9), (r, -r * .1), (r * .80, r * .62), (.0008, r)], [BULB] * 3, 9, seed)
    elif lod == 1: p.disc(Vector(c) - axis * r * .3, axis, r * 1.0, BULB, seg, r * .9, r * .5, seed)
    else: p.disc(Vector(c) - axis * r * .3, axis, r * 1.2, BULB, 4, r * 1.2, 0, seed)


def spine_blend(p):
    """Straps and cables that run over the whole trunk bend with it."""
    p.bone = "Bip01 Spine2"; p.blend = ("Bip01 Spine", lambda v: (1.28 - v.z) / .22); return p


def bauso_parts(head, lod):
    tree = body_tree(head); out = []; hz = head.at; seg = (10, 5, 4, 4)[lod]
    if lod == 0: save_grip("Showman", head, tree)
    hd = Part(head.bone)
    # broken dark glasses: the left lens (his right eye) is half gone, a dead eye looks through
    ez = hz(.475); fy = min(surface(tree, x, ez).y for x in (-.045, -.02, .02, .045)) - .010; n = (18, 12, 8, 6)[lod]
    def rim(s, k, grow=1.0, dy=0.0):
        a = 2 * math.pi * k / n; c, q = math.cos(a), math.sin(a); e = 2.8; r = (abs(c) ** e + abs(q) ** e) ** (-1 / e); x = s * .0375 + .0335 * grow * r * c; z = ez + (.0270 * grow * r * q) + .004 * s * c
        return Vector((x, fy + 6.5 * x * x + dy, z))
    for s in (1, -1):
        ring = [rim(s, k) for k in range(n)]
        if lod < 2: hd.tube(ring + ring[:1], .0042, FRAME, (6, 4, 3)[lod])
        mid = Vector((s * .0375, fy + 6.5 * .0375 ** 2 - .003, ez)); lens = [rim(s, k, .97) for k in range(n)]; jag = random.Random(3)
        if s > 0: hd.add(lens + [mid], [((i + 1) % n, i, n) for i in range(n)], GLASS)
        else:
            tip = [mid + Vector((jag.uniform(-.012, .012), 0, jag.uniform(-.010, .012))) for _ in range(n)]
            for i in range(n):
                if (i / n) % 1 < .30 or (i / n) % 1 > .74 or (lod > 1 and i % 2): hd.add([lens[i], lens[(i + 1) % n], tip[i]], [(1, 0, 2)], GLASS)
        if lod < 2:
            ear = Vector((s * .083, .010, ez + .006)); hd.tube([rim(s, 0 if s > 0 else n // 2), Vector((s * .080, fy + .055, ez + .006)), hw.outside(head, ear, .004)], .0036, FRAME, (5, 4, 3)[lod])
    if lod < 2: hd.tube([rim(-1, 0), Vector((0, fy - .004, ez + .008)), rim(1, n // 2)], .0038, FRAME, (5, 4, 3)[lod])
    # head microphone
    if lod < 2:
        k = (5, 4, 3)[lod]; a = Vector((-.090, .006, ez - .018)); m = Vector((-.026, fy - .022, hz(.20))); hd.disc(a + Vector((.004, 0, 0)), (-1, 0, 0), .024, PLASTIC, (12, 8, 6)[lod], .014, .003)
        hd.tube([a + Vector((-.012, -.01, 0)), Vector((-.098, -.055, hz(.28))), Vector((-.066, fy - .006, hz(.21))), m], .0034, PLASTIC, k); q = (14, 8, 4)[lod]
        lathe(hd, m + Vector((-.006, 0, 0)), (1, -.25, 0), [(.004, -.018), (.017, -.010), (.019, .004), (.012, .016), (.001, .020)], [FOAM] * 4, q)
    # crushed top hat, worn crooked
    M = head.frame(.76, .70) @ R(math.radians(-9), 4, "Y"); d = hw.fit_dome(head, M, 2.2, .003, .004, .125); n = (28, 18, 10, 7)[lod]; A, B, _, cy = d; A += .006; B += .006; H = .215
    def ring(k, z, dent=0.0):
        o = []
        for i in range(n):
            t = 2 * math.pi * i / n; x, y = A * k * math.sin(t), B * k * math.cos(t); fold = dent * math.exp(-((math.atan2(math.sin(t - 2.2), math.cos(t - 2.2))) / .7) ** 2)
            o.append(M @ Vector((x * (1 - fold), y * (1 - fold) + cy, z - .035 * fold * (z > .12))))
        return o
    prof = [(1.0, .004, 0), (1.005, .040, 0), (.985, .090, .05), (1.0, .140, .22), (1.05, H - .008, .16), (1.03, H, .14)] if lod < 2 else [(1.0, .004, 0), (1.0, .040, 0), (1.05, H, .1)]
    rows = [ring(*p) for p in prof]
    hd.grid(rows[:2], BAND, closed=True, flip=True); hd.grid(rows[1:], HAT, closed=True, flip=True); top = sum(rows[-1], Vector()) / n - (M.to_3x3() @ Vector((0, 0, .012)))
    hd.add(rows[-1] + [top], [((i + 1) % n, i, n) for i in range(n)], HAT)
    def brim(k, dz):
        return [M @ Vector((A * math.sin(t) * k, B * math.cos(t) * k + cy, dz + .036 * (k - 1) / .5 * abs(math.sin(t)) ** 2 - .020 * (k - 1) / .5 * math.cos(t) ** 2)) for t in (2 * math.pi * i / n for i in range(n))]
    ks = ((1.0, 1.25, 1.47, 1.5), (1.0, 1.48), (1.0, 1.48), (1.0, 1.45))[lod]
    hd.grid([brim(k, .006) for k in ks], HAT, closed=True); hd.grid([brim(k, -.001) for k in (ks[0], ks[-1])], HAT, closed=True, flip=True)
    if lod < 3:
        for i in range((12, 8, 6)[lod]):
            t = 2 * math.pi * (i + .5) / (12, 8, 6)[lod]; o = Vector((A * 1.02 * math.sin(t), B * 1.02 * math.cos(t) + cy, .023)); bulb(hd, M @ o, M.to_3x3() @ Vector((math.sin(t), math.cos(t), .1)), .0105, seg, lod, i / 12)
    out.append(hd)
    # shoulder boards with bullion fringe and fairground bulbs
    for s, bone in ((1, SHOULDER[0]), (-1, SHOULDER[1])):
        p = Part(bone); c = Vector((s * .205, .020, 1.500)); u, m = (6, 3, 2, 1)[lod], (5, 3, 2, 1)[lod]; rows = []
        for i in range(u + 1):
            row = []
            for k in range(m + 1):
                a, b = i / u - .5, k / m - .5; row.append(c + Vector((s * a * .175, b * .165, -.115 * (a + .5) ** 2.2 - .07 * b * b * 4 * .5 + .010)))
            rows.append(row)
        p.grid(rows, GOLD, flip=s < 0)
        if lod < 3:
            p.grid([[q + Vector((0, 0, -.014)) for q in r] for r in rows], GOLD, flip=s > 0); edge = rows[-1]; fr = [e + Vector((s * .004, 0, -.004)) for e in edge]; lo = [e + Vector((s * .014, 0, -.075 - .012 * ((k * 7) % 3))) for k, e in enumerate(edge)]; p.grid([fr, lo], FRINGE, flip=s < 0); p.grid([[e - Vector((s * .006, 0, 0)) for e in fr], [e - Vector((s * .006, 0, 0)) for e in lo]], FRINGE, flip=s > 0)
            for k, e in enumerate([rows[0][0], rows[u // 2][0], rows[u][0], rows[u][m // 2], rows[u][m], rows[u // 2][m], rows[0][m]][:: (1, 1, 2)[lod]]): bulb(p, e + Vector((s * .004, 0, .008)), (s * .3, 0, 1), .0135, seg, lod, k / 7)
        out.append(p)
    # wide satin lapels, bow tie, a row of bulbs down each edge of the coat
    chest = spine_blend(Part("")); n = (12, 6, 4, 2)[lod]
    for s in (1, -1):
        a, b = [], []
        for i in range(n + 1):
            f = i / n; z = 1.475 - f * .42; x0 = s * (.052 + .040 * f); wide = .085 * math.sin(math.pi * min(1, .22 + f * .72)) ** .8 * (1 - f) ** .35 + .006
            a.append(surface(tree, x0, z, gap=.012)); b.append(surface(tree, x0 + s * wide, z + .012, gap=.014))
        chest.grid([a, b], SATIN, flip=s < 0)
        if lod < 3:
            m = (9, 7, 5)[lod]
            for i in range(m):
                z = 1.42 - i * (.50 / (m - 1)); bulb(chest, surface(tree, s * (.050 + .040 * min(1, (1.475 - z) / .42)), z, gap=.016), (0, -1, .1), .0115, seg, lod, i / 9)
    if lod < 2:
        c = surface(tree, 0, 1.462, gap=.022)
        for s in (1, -1):
            q = [c + Vector((s * x, y, z)) for x, y, z in ((.006, 0, .010), (.066, .004, .034), (.074, .006, -.004), (.062, .004, -.036), (.006, 0, -.010))]; chest.add(q + [v + Vector((0, .014, 0)) for v in q], [(4, 3, 2, 1, 0) if s > 0 else (0, 1, 2, 3, 4)] + [((i + 1) % 5, i, i + 5, (i + 1) % 5 + 5) if s < 0 else (i, (i + 1) % 5, (i + 1) % 5 + 5, i + 5) for i in range(5)], SATIN)
        chest.box(c + Vector((0, -.002, 0)), (.020, .020, .026), GOLD)
    out.append(chest)
    # torn coat tails; the lower half swings with the legs
    for s in (1, -1):
        p = Part("Bip01 Pelvis"); p.blend = (f"Bip01 {'L' if s > 0 else 'R'} Thigh", lambda v: (.80 - v.z) / .30 * .75); n, m = ((10, 8), (6, 5), (3, 3), (2, 2))[lod]; rng = random.Random(7 + s); rows = []
        end = [.47 + .10 * rng.random() + (.10 if k in (2, 5) else 0) + .16 * max(0, (.35 - k / m)) for k in range(m + 1)]
        for i in range(n + 1):
            row = []
            for k in range(m + 1):
                a = math.radians(178 - 98 * k / m) if s > 0 else math.radians(182 + 98 * k / m)      # from the spine round to the side seam
                z = .93 + (end[k] - .93) * i / n; f = i / n; rr = .155 + .055 * f + .012 * math.sin(k * 2.1) * f; row.append(Vector((math.sin(a) * rr * 1.22, -math.cos(a) * rr * 1.02 + .012, z)))
            rows.append(row)
        p.grid(rows, TAIL, flip=s > 0); p.grid([[v - Vector((v.x, v.y, 0)).normalized() * .006 for v in r] for r in rows], TAIL, flip=s < 0, seed=.5); out.append(p)
    # hauling harness: a belt over each shoulder, one round the chest, a ring behind
    har = spine_blend(Part("")); n = (24, 11, 5, 3)[lod]
    for s in (1, -1):
        pts, ac = [], []
        for i in range(n + 1):
            f = math.radians(8 + 200 * i / n); dr = Vector((0, math.cos(f), math.sin(f))); q = i / n; x = s * (.125 - .02 * abs(q - .5)); o = Vector((x, 0, 1.24)); hit = tree.ray_cast(o + dr * .6, -dr, .6)[0]; pts.append((hit or o + dr * .16) + dr * .016); ac.append(Vector((s, 0, 0)))
        har.ribbon(pts, ac, .056, .009, WEB, seed=.2)
    if lod < 3:
        ring_ = [];
        n = (30, 16, 8)[lod]
        for i in range(n + 1):
            f = 2 * math.pi * i / n; dr = Vector((math.sin(f), math.cos(f), 0)); o = Vector((0, 0, 1.185)); hit = tree.ray_cast(o + dr * .6, -dr, .6)[0]; r = min((hit - o).length if hit else .17, .215); ring_.append(o + dr * (r + .012))
        har.ribbon(ring_, Vector((0, 0, 1)), .060, .009, WEB, seed=.6); har.box(ring_[n // 2] + Vector((0, -.008, 0)), (.075, .014, .072), METAL)
        c = ring_[0] + Vector((0, .010, 0))
    if lod < 2:
        k = (12, 8, 5)[lod]; har.tube([c + Vector((.034 * math.cos(2 * math.pi * i / k), .006, .034 * math.sin(2 * math.pi * i / k) - .02)) for i in range(k + 1)], .0065, METAL, (6, 4, 3)[lod])
    out.append(har)
    # a string of fairground lights wound round him, its plug dangling
    if lod < 3:
        w = spine_blend(Part("")); n = (56, 26, 13)[lod]; pts = []
        for i in range(n + 1):
            f = i / n; a = math.radians(-40 + 800 * f); z = 1.385 - .46 * f + .025 * math.sin(a); dr = Vector((math.sin(a), -math.cos(a), 0)); o = Vector((0, 0, z)); hit = tree.ray_cast(o + dr * .5, -dr, .5)[0]; r = min((hit - o).length if hit else .17, .235); pts.append(o + dr * (r + .024 + .006 * math.sin(a * 3)))
        w.tube(pts, .0062, CABLE, (5, 4, 3)[lod]); m = (15, 10, 6)[lod]
        for i in range(m): q = pts[int((i + .5) / m * n)]; bulb(w, q, Vector((q.x, q.y, -.02)), .0165, seg, lod, (i % 4) / 4)
        e = pts[-1]; w.tube([e, e + Vector((.03, -.01, -.10)), e + Vector((.02, 0, -.24))], .0062, CABLE, (5, 4, 3)[lod]); w.box(e + Vector((.02, 0, -.262)), (.030, .022, .046), PLASTIC); out.append(w)
    return {"kit": out}


def anchors(points):
    """Anchor points for the game: bone, offset from the bone and direction, in the rest pose, Unity axes, body units."""
    def info(arm, rep):
        u = lambda p: [round(-p[0], 4) + 0.0, round(p[2], 4), round(-p[1], 4) + 0.0]; g = json.load(open(os.path.join(S.WORK, points + "_grip.json"))); at = lambda n: arm.matrix_world @ arm.data.bones[n].head_local; out = {}
        def put(name, bone, p, d): p = Vector(p); out[name] = dict(bone=bone, position=u(p), fromBone=u(p - at(bone)), direction=u(Vector(d).normalized()))
        hands = {s: (Vector(g[k]["center"]), Vector(g[k]["axis"]) * (-1 if g[k]["axis"][1] > 0 else 1)) for s, k in (("L", "1"), ("R", "-1"))}; put("mouth", "Bip01 Head", g["mouth"], (0, -1, 0))
        if points == "Guard":
            c, a = hands["L"]; put("torchLens", "Bip01 L Hand", c + a * .118, a); c, a = hands["R"]; put("whistleInHand", "Bip01 R Hand", c + a * .086, a); put("whistleOnChest", "Bip01 Spine2", (0, g["mouth"][1] + .02, 1.285), (0, -1, 0)); put("keys", "Bip01 Pelvis", (-.12, -.13, .92), (0, -1, 0))
        else:
            for s in "LR": put("cartGrip" + s, f"Bip01 {s} Hand", *hands[s])
            put("harnessRing", "Bip01 Spine2", (0, .20, 1.185), (0, 1, 0))
        rep["anchors"] = dict(axes="Unity, mét, tư thế nghỉ, chưa nhân tỉ lệ thân; toạ độ xương = bindpose của xương * position", points=out)
    return info


S.SAME = (BULB,)
S.SPECIALS["Showman"] = dict(info=anchors("Showman"), margin=.002, share=True, body="Male_Adult_05", parts=bauso_parts, edit=bauso_edit, variants={"": ("kit",)}, limit=(6900, 2400, 900, 240), scale=(1.0, .55, .34, .24))
S.LOOK["Showman"] = ("haul", "Male_Adult_01")
S.POSES["haul"] = (("hips", "X", 10), ("spine", "X", 14), ("chest", "X", 6), ("neck", "X", -10), ("head", "X", -6), ("head", "Y", 7), ("left.upperArm", "Y", 26), ("right.upperArm", "Y", -26), ("left.upperArm", "X", 28), ("right.upperArm", "X", 28),
                   ("left.lowerArm", "X", 6), ("right.lowerArm", "X", 6), ("left.upperLeg", "X", -30), ("left.lowerLeg", "X", 26), ("right.upperLeg", "X", 16), ("right.lowerLeg", "X", 14))


def save_grip(name, head, tree):
    """Grip centre and bar axis of the closed hands, and the mouth, for the clip builder."""
    z = head.at(.19); m = surface(tree, 0, z); json.dump({**{str(k): dict(center=list(v["center"]), axis=list(v["axis"])) for k, v in GRIP.items()}, "mouth": list(m)}, open(os.path.join(S.WORK, name + "_grip.json"), "w"))


# --- Ông Gác ---------------------------------------------------------------------------------
KEPI, KBAND, VISOR, BADGE, KEYS, RINGK, TORCH, LENS, WHISTLE, LANYARD, SLIPPER, BELT = range(2, 14)
AXES = {"Pelvis": ("Pelvis", "Spine", .90), "Spine": ("Pelvis", "Spine2", .87), "Spine1": ("Spine", "Neck", .86), "Spine2": ("Spine", "Neck", .86),
        **{f"{s} {a}": (f"{s} {a}", f"{s} {b}", k) for s in "LR" for a, b, k in (("UpperArm", "Forearm", .80), ("Forearm", "Hand", .82), ("Thigh", "Calf", .80), ("Calf", "Foot", .78), ("Clavicle", "UpperArm", .90))}, "Neck": ("Neck", "Head", .86)}


def guard_edit(head, ob, lod):
    """Thin old man with a small hump, bare feet raised onto slippers, hands closed."""
    bm, dl, g = open_mesh(head, ob); arm = head.arm; at = lambda n: arm.matrix_world @ arm.data.bones["Bip01 " + n].head_local; seg = {g[k]: (at(a), (at(b) - at(a)).normalized(), f) for k, (a, b, f) in AXES.items()}
    feet = [g[k] for k in ("L Foot", "R Foot", "L Toe0", "R Toe0")]
    for v in bm.verts:
        c = v.co.copy(); m = Vector()
        for i, w in v[dl].items():
            if i in seg: a, d, f = seg[i]; o = a + d * (c - a).dot(d); m += (c - o) * (f - 1) * w
        v.co = c + m; t = sum(v[dl].get(g[n], 0) for n in ("Spine1", "Spine2", "Neck", "L Clavicle", "R Clavicle"))
        if t > .05 and c.y > -.02: v.co.y += .034 * t * math.exp(-((c.z - 1.40) / .10) ** 2) * max(0, 1 - (c.x / .20) ** 2)
        if t > .05 and c.y < 0 and c.z < 1.42: v.co.y += .020 * t * math.exp(-((c.z - 1.28) / .10) ** 2)
        if sum(v[dl].get(i, 0) for i in feet) > .3 and c.z < .16: v.co.z += .022 * max(0, 1 - c.z / .16)
    for s in (1, -1):
        k = curl(bm, dl, g["L Hand" if s > 0 else "R Hand"], s, radius=.022 if s > 0 else .016)
        if lod == 0: GRIP[s] = k
    close_mesh(ob, bm)


def whistle_at(p, c, f, up, lod):
    """A pea whistle: round body, flat mouthpiece along f."""
    f = Vector(f).normalized(); r = f.cross(Vector(up)).normalized(); u = r.cross(f); k = (12, 7, 5)[lod]
    lathe(p, c, r, [(.002, -.011), (.0135, -.010), (.0135, .010), (.002, .011)], [WHISTLE] * 3, k); q = [Vector(c) + r * a + u * b + f * e for e in (0, .034) for a, b in ((-.009, .003), (.009, .003), (.009, .0135 - .001 * 0), (-.009, .0135))]
    p.add(q, [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], WHISTLE)


def guard_parts(head, lod):
    tree = body_tree(head); kit_, hang, hand = [], [], []
    if lod == 0: save_grip("Guard", head, tree)
    hd = Part(head.bone); M = head.frame(.76, .68); d = hw.fit_dome(head, M, 2.2, .003, .004, .125); A, B, _, cy = d; A += .005; B += .005; n = (28, 18, 11, 8)[lod]
    def ring(k, z, front=0.0, back=0.0):
        o = []
        for i in range(n): t = 2 * math.pi * i / n; c = math.cos(t); o.append(M @ Vector((A * k * math.sin(t), B * k * math.cos(t) + cy, z + (front * max(c, 0) + back * max(-c, 0)))))
        return o
    prof = [(1.0, -.004, 0, 0), (1.02, .046, 0, 0), (1.21, .092, .022, -.012), (1.17, .100, .024, -.012)] if lod < 3 else [(1.0, -.004, 0, 0), (1.21, .092, .022, -.012)]
    rows = [ring(*q) for q in prof]; hd.grid(rows[:2], KBAND if lod < 3 else KEPI, closed=True, flip=True)
    if len(rows) > 2: hd.grid(rows[1:], KEPI, closed=True, flip=True)
    top = sum(rows[-1], Vector()) / n + M.to_3x3() @ Vector((0, 0, .006)); hd.add(rows[-1] + [top], [((i + 1) % n, i, n) for i in range(n)], KEPI)
    m = (12, 8, 4, 3)[lod]; sp = math.radians(62); a, b = [], []
    for i in range(m + 1):
        t = -sp + 2 * sp * i / m; w = 1 - abs(2 * i / m - 1) ** 2.4; a.append(M @ Vector((A * 1.01 * math.sin(t), B * 1.01 * math.cos(t) + cy, .006))); b.append(M @ Vector(((A * 1.01 + .012 * w) * math.sin(t), (B * 1.01 + .062 * w) * math.cos(t) + cy, .006 - .026 * w)))
    face = lambda A_, B_, flip: hd.grid([A_, B_], VISOR, flip=flip); up = (a[1] - a[0]).cross(b[0 + m // 2] - a[m // 2]).z > 0; face(a, b, not up); face([v - Vector((0, 0, .004)) for v in a], [v - Vector((0, 0, .004)) for v in b], up)
    if lod < 3:
        q = M @ Vector((0, B * 1.125 + cy, .078)); hd.disc(q, (0, -1, .35), .021, BADGE, (12, 8, 5)[lod], .004, .004)
        if lod < 2: hd.tube([a[i] + (b[i] - a[i]) * .10 + Vector((0, 0, .007)) for i in range(m + 1)], .0035, BADGE, (5, 3)[lod], .5)
    kit_.append(hd)
    # belt, ring of keys on the right hip
    pe = Part("Bip01 Pelvis"); n = (26, 14, 8)[min(lod, 2)]
    if lod < 3:
        pts = []
        for i in range(n + 1): t = 2 * math.pi * i / n; dr = Vector((math.sin(t), -math.cos(t), 0)); o = Vector((0, .01, .985)); hit = tree.ray_cast(o + dr * .5, -dr, .5)[0]; pts.append(o + dr * (min((hit - o).length if hit else .15, .19) + .006))
        pe.ribbon(pts, Vector((0, 0, 1)), .034, .006, BELT); pe.box(pts[0] + Vector((0, -.005, 0)), (.044, .008, .036), BADGE, .5)
    o = Vector((-.62, -.78, 0)).normalized(); h0 = Vector((0, .01, .985)); hit = tree.ray_cast(h0 + o * .5, -o, .5)[0]; h = h0 + o * (min((hit - h0).length if hit else .15, .19) + .022); side = Vector((-o.y, o.x, 0)); k = (14, 9, 6, 4)[lod]; c = h + Vector((0, 0, -.062))
    if lod < 3: pe.tube([h + Vector((0, 0, .018)), h + Vector((0, 0, -.026))], .005, RINGK, (6, 4, 3)[lod])
    pe.tube([c + (side * math.cos(2 * math.pi * i / k) + Vector((0, 0, 1)) * math.sin(2 * math.pi * i / k)) * .034 for i in range(k + 1)], .0035, RINGK, (5, 3, 3, 3)[lod]); rng = random.Random(4)
    for i in range((9, 6, 3, 1)[lod]):
        t = -math.pi / 2 + (i - (9, 6, 3, 1)[lod] / 2 + .5) * .26 * (9 / (9, 6, 3, 1)[lod]) * .7; r = side * math.cos(t) + Vector((0, 0, math.sin(t))); s0 = c + r * .034 + o * (rng.uniform(-.010, .014)); L = rng.uniform(.052, .078); w = side * -math.sin(t) + Vector((0, 0, math.cos(t))); w = (w + o * rng.uniform(-.9, .9)).normalized(); dn = (r * .6 + Vector((0, 0, -1))).normalized(); wide = (1, 1, 1.4, 3)[lod]
        q = [s0 + w * .0125 * wide, s0 - w * .0125 * wide, s0 + dn * .024 - w * .0125 * wide, s0 + dn * .026 - w * .004 * wide, s0 + dn * L - w * .004 * wide, s0 + dn * L + w * .007 * wide, s0 + dn * .026 + w * .004 * wide, s0 + dn * .024 + w * .0125 * wide]; pe.add(q, [tuple(range(8)), tuple(reversed(range(8)))], KEYS, None, i / 9)
    kit_.append(pe)
    # torch in the left fist
    t = Part("Bip01 L Hand"); g = GRIP[1]; ax = g["axis"]; ax = ax if ax.y < 0 else -ax; k = (14, 9, 6, 4)[lod]
    pr = [(.002, -.105), (.019, -.104), (.021, -.060), (.021, .058), (.033, .088), (.034, .118), (.030, .119)]; lathe(t, g["center"], ax, pr if lod < 2 else [pr[1], pr[3], pr[5]], [TORCH] * 6, k); lathe(t, g["center"], ax, [(.030, .119), (.029, .114), (.001, .113)] if lod < 2 else [(.034, .118), (.001, .118)], [LENS] * 2, k); kit_.append(t)
    # honeycomb slippers
    for s, side_ in ((1, "L"), (-1, "R")):
        f = Part(f"Bip01 {side_} Foot"); f.blend = (f"Bip01 {side_} Toe0", lambda v: (-.085 - v.y) / .05); dr = Vector((.034 * s, -.132, 0)).normalized(); sd = Vector((-dr.y, dr.x, 0)); c = Vector((.136 * s, -.055, 0)); k = (18, 10, 7, 5)[lod]; o = []
        for i in range(k): a = 2 * math.pi * i / k; e = math.cos(a); o.append(c + dr * e * .146 + sd * math.sin(a) * (.052 + .008 * e) * (1 if abs(e) < .5 else (1 - (abs(e) - .5) ** 2 * .3)))
        f.grid([[v + Vector((0, 0, .001)) for v in o], [v + Vector((0, 0, .024)) for v in o]], SLIPPER, closed=True, flip=s * 0 > 1); f.add([v + Vector((0, 0, .024)) for v in o], [tuple(range(k))], SLIPPER, None, .2); f.add([v + Vector((0, 0, .001)) for v in o], [tuple(reversed(range(k)))], SLIPPER, None, .4)
        m = (9, 6, 4, 2)[lod]; rows = []
        for y in ((-.115, -.080, -.045) if lod < 2 else (-.115, -.045)):
            row = []; q = c + dr * -(y + .055)
            for i in range(m + 1):
                a = math.pi * i / m; e = (sd * math.cos(a) + Vector((0, 0, 1)) * math.sin(a)); p0 = q + Vector((0, 0, .026)); hit = tree.ray_cast(p0 + e * .2, -e, .2)[0]; row.append(p0 + e * (min(max((hit - p0).length if hit else .045, .030), .075) + .007) if 0 < i < m else p0 + e * .054)
            rows.append(row)
        f.grid(rows, SLIPPER, flip=False, seed=.6)
        if lod < 2: f.grid(rows, SLIPPER, flip=True, seed=.9)
        kit_.append(f)
    # whistle on a cord, hanging or in the right hand
    ch = Part("Bip01 Spine2"); e = surface(tree, 0, 1.285, gap=.020); k = (5, 3, 3, 3)[lod]
    if lod < 3:
        q = (7, 4, 2)[lod]
        for s in (1, -1): ch.tube([surface(tree, s * .062 * (1 - i / q) ** .8, 1.468 - (1.468 - 1.305) * i / q, gap=.008) for i in range(q + 1)], .0035, LANYARD, k)
        hang.append(ch); wh = Part("Bip01 Spine2"); whistle_at(wh, e, (0, 0, 1), (0, -1, 0), lod); hang.append(wh)
        ha = Part("Bip01 R Hand"); g = GRIP[-1]; ax = g["axis"] if g["axis"].y < 0 else -g["axis"]; whistle_at(ha, g["center"] + ax * .052, ax, (0, 0, 1), lod); ha.tube([g["center"] + ax * .045, g["center"] - ax * .03, g["center"] - ax * .055 + Vector((0, 0, -.03)), g["center"] - ax * .06 + Vector((0, 0, -.11))][::(1, 1, 3)[lod]], .0035, LANYARD, k); hand.append(ha)
    return {"kit": kit_, "hang": hang, "hand": hand}


S.SPECIALS["Guard"] = dict(high=(BADGE,), info=anchors("Guard"), margin=.002, share=True, body="Male_Adult_05", parts=guard_parts, edit=guard_edit, variants={"": ("kit", "hang"), "_Whistle": ("kit", "hand")}, limit=(2900, 1400, 520, 170), scale=(1.0, .60, .40, .28))
S.LOOK["Guard"] = ("sweep", "Male_Adult_01")
S.POSES["sweep"] = (("hips", "X", 8), ("spine", "X", 12), ("chest", "X", 12), ("neck", "X", 0), ("head", "X", -18), ("left.upperArm", "Y", 34), ("right.upperArm", "Y", -34), ("left.upperArm", "X", -16), ("left.lowerArm", "X", -22), ("right.upperArm", "X", 4), ("right.lowerArm", "X", -16),
                    ("left.upperLeg", "X", -16), ("left.lowerLeg", "X", 14), ("right.upperLeg", "X", 8), ("right.lowerLeg", "X", 10))


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    import special_cart; special = {"Cart": special_cart.CART}.get(a[1])
    fn = (special or {"bake": S.bake, "finish": S.finish, "preview": S.preview})[a[0]]
    fn(*a[2:]) if special else fn(a[1])
