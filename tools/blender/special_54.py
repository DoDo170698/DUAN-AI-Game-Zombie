"""Câu Điện (Cable) and Gánh (Porter), .tmp/handoff/5.4.md. Same steps as special_build.py:
   ... --python tools/blender/special_54.py -- bake|finish|preview Cable|Porter|Props|...
Props = the pole and the two baskets of the Porter, loose static meshes on their own atlas.
World here: Z up, face towards -Y, metres; the character's right is -X. Unity mirrors X (u() below)."""
import json, math, os, random, sys
import bpy, bmesh
import numpy as np
from mathutils import Matrix, Vector

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import special_build as S  # noqa: E402
import special_boss as B  # noqa: E402
from special_build import Part, T, R, lathe, body_tree, lib, hw, kit  # noqa: E402
from special_boss import open_mesh, spine_blend, surface  # noqa: E402

V = Vector
u = lambda p: [round(-p[0], 4) + 0.0, round(p[2], 4) + 0.0, round(-p[1], 4) + 0.0]
WIRE, COPPER, TIP, ROD, HOOK, HAIR, METER, GLASS, TAPE = range(2, 11)
HAT, HATIN, STRAP, SCARF, FLAP, BUTTON, CLOG, THONG = range(2, 10)


# --- shared ----------------------------------------------------------------------------------
def islands(bm, uvl):
    """Pieces of the body's layout: [(faces, verts, low corner, high corner)]."""
    fs = list(bm.faces); up = list(range(len(fs))); edge = {}
    def top(i):
        while up[i] != i: up[i] = up[up[i]]; i = up[i]
        return i
    for i, f in enumerate(fs):
        for l in f.loops:
            a, b = (tuple(round(c, 4) for c in q[uvl].uv) for q in (l, l.link_loop_next)); k = (min(a, b), max(a, b))
            if k in edge: up[top(i)] = top(edge[k])
            else: edge[k] = i
    g = {}
    for i, f in enumerate(fs): g.setdefault(top(i), []).append(f)
    out = []
    for q in g.values():
        vs = {v for f in q for v in f.verts}; lo, hi = lib.bounds([v.co for v in vs]); out.append((q, vs, V(lo), V(hi)))
    return out


def curl(bm, dl, group, side, wrist, start, radius, share=1.0):
    """Closes an open hand round a bar; direction of the fingers and palm measured from the hand itself."""
    flip = lambda v: V((v.x * side, v.y, v.z)); w = V((abs(wrist.x), wrist.y, wrist.z)); vs = [v for v in bm.verts if v[dl].get(group, 0) > .3 and v.co.x * side > .3]
    q = np.array([flip(v.co) - w for v in vs]); far = q[np.linalg.norm(q, axis=1) > .07]; d = V(far.mean(0)).normalized(); c = far - far.mean(0); _, _, ax = np.linalg.svd(c, full_matrices=False); n = V(ax[2]); n = (n - d * n.dot(d)).normalized()
    if n.dot(V((-1, 0, -.5))) < 0: n = -n
    hs = sorted((flip(v.co) - w).dot(n) for v in vs if (flip(v.co) - w).dot(d) > .05); h0 = hs[len(hs) // 2]
    for v in vs:
        p = flip(v.co) - w; s, h = p.dot(d), p.dot(n) - h0
        if s <= start: continue
        a = min((s - start) / radius * share, 3.9); r = max(radius - h, .004); v.co = flip(w + p + d * (start + r * math.sin(a) - s) + n * (radius - r * math.cos(a) - h))
    a = d.cross(n).normalized(); a = -a if a.y > 0 else a
    return dict(center=list(flip(w + d * start + n * (h0 + radius))), axis=list(flip(a)), finger=list(flip(d)))


def close(ob, bm):
    bm.transform(ob.matrix_world.inverted()); me = ob.data; bm.to_mesh(me); bm.free()
    if "custom_normal" in me.attributes: me.attributes.remove(me.attributes["custom_normal"])
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons)); me.set_sharp_from_angle(angle=math.radians(60)); me.update()


GRIP = {}


def store(name, head, tree):
    m = surface(tree, 0, head.at(.19)); json.dump({**{str(k): v for k, v in GRIP.items()}, "mouth": list(m)}, open(os.path.join(S.WORK, name + "_grip.json"), "w"))


def bone(head, n): return head.arm.matrix_world @ head.arm.data.bones["Bip01 " + n].head_local
def lerp(x, xs, ys): return float(np.interp(x, xs, ys))


def ring_hit(tree, o, dr, most, reach=.6):
    """Distance from o along dr to the outside of the body, at most `most`."""
    h = tree.ray_cast(o + dr * reach, -dr, reach)[0]; return min((h - o).length if h else most, most)


# --- Câu Điện --------------------------------------------------------------------------------
def cable_edit(head, ob, lod):
    """The polo shirt becomes a vest: the collar goes, sleeves shrink to bare arms, hands close round the cable ends."""
    bm, dl, g = open_mesh(head, ob); uvl = bm.loops.layers.uv.active; isl = islands(bm, uvl); dead = []
    for fs, vs, lo, hi in isl:
        if lo.z > 1.40 and hi.z < 1.60 and hi.x - lo.x > .11 and hi.x - lo.x < .17 and lo.y < -.06 and hi.y > .04 and len(fs) < 60: dead += fs                          # the collar
        elif hi.x - lo.x < .24 and min(abs(lo.x), abs(hi.x)) > .12 and lo.z > 1.15 and hi.z < 1.50:                                                                   # a sleeve
            s = "L" if lo.x > 0 else "R"; a, b = bone(head, s + " UpperArm"), bone(head, s + " Forearm"); d = (b - a).normalized(); L = (b - a).length
            for v in vs:
                t = (v.co - a).dot(d); ax = a + d * t; o = v.co - ax; k = max(0, min(1, (t - .015) / .07)); r = lerp(t, (0, .10, L), (.056, .050, .046)); v.co = ax + o * (1 - k) + o.normalized() * r * k
        elif hi.z - lo.z > .55 and lo.z > .8 and hi.z < 1.60 and hi.x < .25:                                                                                           # the shirt: neck band tucked under the skin
            for v in vs:
                k = max(0, min(1, (v.co.z - 1.445) / .035)) * (abs(v.co.x) < .11); c = V((0, .012, v.co.z)); v.co = c + (v.co - c) * (1 - .62 * k) - V((0, 0, .03 * k))
    bmesh.ops.delete(bm, geom=dead, context="FACES")
    for s in (1, -1):
        k = curl(bm, dl, g["L Hand" if s > 0 else "R Hand"], s, bone(head, "L Hand"), .084, .018)
        if lod == 0: GRIP[s] = k
    close(ob, bm)


def spiral(p, tree, a, b, turns, phase, n, seg, mat, seed, r=.0055, most=.075, gap=.004):
    d = (b - a).normalized(); e1 = d.cross(V((0, 0, 1))).normalized(); e2 = d.cross(e1); pts = []
    for i in range(n + 1):
        f = i / n; an = 2 * math.pi * (turns * f) + phase; dr = e1 * math.cos(an) + e2 * math.sin(an); c = a.lerp(b, f); pts.append(c + dr * (ring_hit(tree, c, dr, most, .16) + gap + r * .6))
    p.tube(pts, r, mat, seg, seed); return pts


HOOK_R = .092


def cable_parts(head, lod):
    tree = body_tree(head); out = []; rng = random.Random(21); sg = (5, 4, 3, 3)[lod]
    if lod == 0: store("Cable", head, tree)
    # hair standing on end
    hd = Part(head.bone); c = V((0, head.c.y + .010, head.c.z + .012)); n = (96, 40, 16, 8)[lod]; g = math.pi * (3 - math.sqrt(5))
    for i in range(n):
        z = .10 + .88 * (i + .5) / n; q = math.sqrt(1 - z * z); dr = V((q * math.cos(i * g), q * math.sin(i * g), z))
        if dr.y < -.55 and z < .62: continue
        hit = head.skin.ray_cast(c + dr * .3, -dr, .3)[0] or c + dr * .10; dr = (dr + V((rng.uniform(-.32, .32), rng.uniform(-.18, .30), rng.uniform(-.10, .34)))).normalized(); L = (rng.uniform(.040, .080) if rng.random() < .45 else rng.uniform(.080, .128)) * (1.1 if lod > 1 else 1); w = (.0105, .015, .024, .034)[lod]
        a = dr.cross(V((.3, .5, .8))).normalized(); b = dr.cross(a); base = [hit - dr * .012 + (a * math.cos(k * 2.0944) + b * math.sin(k * 2.0944)) * w for k in range(3)]; bend = hit + dr * L * .55 + a * rng.uniform(-.008, .008); tip = hit + dr * L + a * rng.uniform(-.02, .02)
        if lod < 2:
            mid = [bend + (a * math.cos(k * 2.0944) + b * math.sin(k * 2.0944)) * w * .55 for k in range(3)]; hd.add(base + mid + [tip], [(k, (k + 1) % 3, 3 + (k + 1) % 3, 3 + k) for k in range(3)] + [(3 + k, 3 + (k + 1) % 3, 6) for k in range(3)], HAIR, None, i / n)
        else: hd.add(base + [tip], [(k, (k + 1) % 3, 3) for k in range(3)], HAIR, None, i / n)
    out.append(hd)
    # coils of cable: a bundle round the neck, one from the right shoulder to the left hip, loose turns round the belly
    w = spine_blend(Part("")); n = (28, 18, 10, 6)[lod]
    for k in range((6, 4, 3, 1)[lod]):
        s = (k * .37) % 1; sx, sy = .128 + .016 * rng.random(), .112 + .012 * rng.random(); z0 = 1.478 + .012 * (k % 3); tilt = rng.uniform(-.02, .03); ph = rng.uniform(0, 6); pts = []
        for i in range(n + 1):
            a = 2 * math.pi * i / n; dr = V((math.sin(a), -math.cos(a), 0)); front = max(0, -dr.y); z = z0 - .11 * front ** 1.6 + tilt * dr.x + .006 * math.sin(3 * a + ph); o = V((0, .012, z)); most = math.hypot(sx * dr.x, sy * dr.y) + .012 * k * .4
            h = ring_hit(tree, o, dr, .20, .4) + .010 + .010 * (k % 2); pts.append(o + dr * max(most, h))
        w.tube(pts, (.0075, .008, .0095, .022)[lod], WIRE, sg, s)
    m = (28, 18, 10, 6)[lod]; e2 = V((-.52, 0, .85)).normalized()
    for k in range((5, 4, 2, 1)[lod]):
        pts = []
        for i in range(m + 1):
            a = 2 * math.pi * i / m; dr = (V((0, -1, 0)) * math.cos(a) + e2 * math.sin(a)).normalized(); o = V((.018 * (k - 2), 0, 1.235 + .012 * (k - 2))); pts.append(o + dr * (ring_hit(tree, o, dr, .285) + .011 + .009 * (k % 2)))
        w.tube(pts, (.0068, .0075, .009, .02)[lod], WIRE, sg, (k * .37 + .1) % 1)
    if lod < 3:
        for k in range((3, 2, 1)[lod]):
            n2 = (40, 22, 11)[lod]; pts = []
            for i in range(n2 + 1):
                f = i / n2; a = 2 * math.pi * 2.2 * f + k * 2.1; dr = V((math.sin(a), -math.cos(a), 0)); o = V((0, 0, 1.17 - .22 * f + .03 * math.sin(a + k))); pts.append(o + dr * (ring_hit(tree, o, dr, .205, .27) + .008 + .004 * k + .010 * max(0, math.sin(a * 1.7 + k)) ** 4))
            w.tube(pts, .0062, WIRE, sg, (k * .37 + .2) % 1)
            # a stripped end hangs loose, one strand still live
            e = pts[-1]; dn = V((rng.uniform(-.03, .03), -.02, -.16 - .05 * k)); w.tube([e, e + dn * .5 + V((.012, -.012, 0)), e + dn], .0062, WIRE, sg, (k * .37 + .2) % 1); w.tube([e + dn, e + dn * 1.24], .0030, COPPER, 3, .1); w.tube([e + dn * 1.24, e + dn * 1.31], .0030, TIP, 3, .9)
    out.append(w)
    # the hooked pole on his back
    p = Part("Bip01 Spine2"); a, b = V((.150, .190, .93)), V((-.205, .215, 1.93)); d = (b - a).normalized(); p.tube([a, a.lerp(b, .5), b], (.0125, .013, .014, .018)[lod], ROD, (8, 6, 4, 3)[lod]); m = (12, 8, 5, 3)[lod]; side = V((-1, 0, 0)); side = (side - d * side.dot(d)).normalized(); r = HOOK_R
    hook = [b - d * .10, b + d * .05] + [b + d * (.05 + r * math.sin(t)) + side * (r - r * math.cos(t)) for t in (math.radians(215) * i / m for i in range(1, m + 1))]
    p.tube(hook[:-1], (.0095, .010, .012, .015)[lod], HOOK, (6, 4, 3, 3)[lod]); p.tube(hook[-2:], (.0088, .0095, .0115, .0145)[lod], TIP, (6, 4, 3, 3)[lod], .9)
    if lod < 2:
        for f in (.10, .52, .90): p.tube([a.lerp(b, f - .03), a.lerp(b, f + .03)], .0158, TAPE, 8 - 2 * lod, f)
        p.tube([b - d * .06 + V((0, .014, 0)), b.lerp(a, .25) + V((.03, .03, 0)), V((-.02, .20, 1.40))], .006, WIRE, sg, .47)
    out.append(p)
    # an electricity meter hung on his belly
    if lod < 3:
        p = Part("Bip01 Spine"); q = surface(tree, .035, 1.105, gap=.045); p.stack([(.128, .062, .012, q.z - .085), (.134, .068, .014, q.z - .078), (.134, .068, .014, q.z + .078), (.128, .062, .012, q.z + .085)], (2, 1, 0)[lod], METER, c=(q.x, q.y), bottom=METER, top=METER)
        lathe(p, (q.x, q.y - .033, q.z + .018), (0, -1, 0), [(.050, 0), (.050, .018), (.040, .030), (.001, .034)] if lod < 2 else [(.050, 0), (.040, .028), (.001, .03)], [GLASS] * 3, (18, 10, 6)[lod], .3); p.box((q.x, q.y - .036, q.z - .056), (.080, .010, .026), METER, .5); out.append(p)
    # cable up both arms and a bunch of bare copper in each fist
    for s, k in ((1, "L"), (-1, "R")):
        sh, el, wr = (bone(head, f"{k} {x}") for x in ("UpperArm", "Forearm", "Hand")); d1, d2 = (el - sh).normalized(), (wr - el).normalized(); g = GRIP[s]; c, ax = V(g["center"]), V(g["axis"])
        ua, fa = Part(f"Bip01 {k} UpperArm"), Part(f"Bip01 {k} Forearm")
        for j in range((3, 2, 1, 1)[lod]):
            sd = (j * .37 + .05 * s) % 1; q = .0058 if lod < 2 else (.0085, .013)[lod - 2]; n = (24, 14, 7, 4)[lod]; tn = (2.6, 2.6, 2, 1.5)[lod]
            spiral(ua, tree, sh + d1 * .075, el - d1 * .03, tn, j * 1.9, n, sg, WIRE, sd, q); spiral(fa, tree, el + d2 * .03, wr - d2 * .015, tn + .4, j * 1.9 + 1, n, sg, WIRE, sd, q)
        out += [ua, fa]; h = Part(f"Bip01 {k} Hand"); r = (.0115, .012, .013, .016)[lod]; e = c + ax * .078
        h.tube([wr + V((0, .03, .012)), c - ax * .075 + V((0, 0, .012)), c - ax * .02, e], r, WIRE, (8, 6, 4, 3)[lod], .37 if s > 0 else .02)
        if lod < 2: h.tube([e - ax * .012, e + ax * .006], r * 1.25, TAPE, (8, 6)[lod], .2)
        m = (15, 8, 4, 2)[lod]; e1 = ax.cross(V((0, 0, 1))).normalized(); e2_ = ax.cross(e1)
        for i in range(m):
            t = 2 * math.pi * i * .382; o = e1 * math.cos(t) + e2_ * math.sin(t); f = ((i * 5) % m + .5) / m; sp = .012 + .066 * f; L = .150 - .055 * f + .016 * math.sin(i * 2.1); q = (.0021, .0030, .0050, .0085)[lod]
            mid = e + ax * L * .45 + o * (.006 + sp * .22); end = e + ax * L + o * sp; tip = end + (end - mid).normalized() * (.013, .015, .020, .024)[lod]; hot = mid.lerp(end, .45); h.tube([e + o * .005, mid, hot][::(1, 1, 2, 2)[lod]], q, COPPER, 3, i / m)
            if lod < 2: h.tube([hot, end], q, TIP, 3, .3); bent(h, [end, tip], [q, q * .3], TIP, 3, .9)
            else: h.tube([hot, tip], q, TIP, 3, .9)
        out.append(h)
        if lod == 0: GRIP[s]["tip"] = list(c + ax * .185)
    if lod == 0: GRIP["hook"] = list(hook[-1]); store("Cable", head, tree)
    return {"kit": out}


def cable_info(arm, rep):
    g = json.load(open(os.path.join(S.WORK, "Cable_grip.json"))); at = lambda n: arm.matrix_world @ arm.data.bones["Bip01 " + n].head_local; out = {}
    def put(n, b, p, d): p = V(p); out[n] = dict(bone="Bip01 " + b, position=u(p), fromBone=u(p - at(b)), direction=u(V(d).normalized()))
    for k, s in (("1", "L"), ("-1", "R")): put("wireTip" + s, s + " Hand", g[k]["tip"], g[k]["axis"])
    a, b = V((.150, .190, .93)), V((-.205, .215, 1.93)); d = (b - a).normalized(); put("hookTip", "Spine2", V(g["hook"]), (-.4, 0, -1)); put("chest", "Spine2", (0, -.15, 1.30), (0, -1, 0)); put("mouth", "Head", g["mouth"], (0, -1, 0)); put("meter", "Spine", (.035, -.20, 1.12), (0, -1, 0))
    rep["anchors"] = dict(axes="Unity, mét, tư thế nghỉ; toạ độ xương = bindpose của xương * position", points=out); rep["emission"] = dict(colours=dict(tips="d9f7ff", burns="58c8ff"), idAlpha="1 = đầu dây và móc, 0,5 = vết cháy và mặt công tơ, 0 = còn lại")


S.SPECIALS["Cable"] = dict(body="Male_Adult_01", parts=cable_parts, edit=cable_edit, info=cable_info, variants={"": ("kit",)}, limit=(10500, 3600, 950, 330), scale=(1.0, .50, .32, .24), margin=.0015, share=True)


# --- Gánh: the body --------------------------------------------------------------------------
YAW = math.radians(35); ALONG = V((-math.sin(YAW), -math.cos(YAW), 0))                         # the pole from her right shoulder towards the front basket
CONTACT = V((-.122, .045, 1.505))                                                              # middle of the pole over the right shoulder, rest pose
ARM_ = 1.15                                                                                    # hanging points from the middle of the pole
DROP = .72                                                                                     # hanging point to the middle of a basket


def smooth(a, b, x): x = max(0, min(1, (x - a) / (b - a))); return x * x * (3 - 2 * x)


def porter_edit(head, ob, lod):
    """The fitted jacket is let out and tucked under the loose blouse tails, the jeans become wide trousers that bend softly at the
    knee, the front of the shoe is lifted for a wooden clog, the right hand closes round the pole."""
    bm, dl, g = open_mesh(head, ob); uvl = bm.loops.layers.uv.active; kn = bone(head, "L Calf").z
    for fs, vs, lo, hi in islands(bm, uvl):
        if lo.z < .12 and hi.z > .9:                                                           # a trouser leg
            s = 1 if (lo.x + hi.x) > 0 else -1; th, ca = g["L Thigh" if s > 0 else "R Thigh"], g["L Calf" if s > 0 else "R Calf"]
            for v in vs:
                z = v.co.z; k = smooth(.66, .12, z); c = V((s * lerp(z, (.10, .52, .95), (.123, .108, .092)), lerp(z, (.10, .52, .95), (.048, .033, .02)), z)); o = v.co - c; e = 1.05 if z < .80 else 1 + .05 * smooth(.95, .80, z); v.co = c + V((o.x * (e + .42 * k), o.y * (e + .36 * k), 0))
                if z < .17: v.co.z -= .012 * (1 - (z - .08) / .09)
                w = v[dl]; t = w.get(th, 0) + w.get(ca, 0)
                if lod < 3 and t > .2 and abs(z - kn) < .13: q = smooth(kn - .13, kn + .13, z) * t; w[th], w[ca] = q, t - q
        elif hi.z < .18 and lo.z < .06:                                                        # foot: room for the wood under the toes
            for v in vs: v.co.z += .017 * max(0, 1 - v.co.z / .115)
        elif lo.z > .93 and hi.z < 1.60 and hi.x - lo.x < .40 and max(abs(lo.x), abs(hi.x)) < .20:
            for v in vs:
                k = math.exp(-((v.co.z - 1.10) / .10) ** 2); v.co.x *= 1 + .08 * k; v.co.y = .015 + (v.co.y - .015) * (1 + .10 * k); q = 1 - .24 * smooth(1.062, 1.020, v.co.z); v.co.x *= q; v.co.y = .015 + (v.co.y - .015) * q
    for s in (1, -1):
        k = curl(bm, dl, g["L Hand" if s > 0 else "R Hand"], s, bone(head, "L Hand"), .076, .021, 1.0 if s < 0 else .38)
        if lod == 0: GRIP[s] = k
    close(ob, bm)


def porter_parts(head, lod):
    tree = body_tree(head); out = []; rng = random.Random(31)
    if lod == 0: store("Porter", head, tree)
    # a wide leaf hat, torn on one side
    hd = Part(head.bone); m = head.frame(.72, .74); inv = m.inverted(); rad_, tall = .238, .178; by = .004; need = 0
    for pts, gap in ((head.solid, .004), (head.cards, -.006)):
        for q in pts:
            p = inv @ q; o = math.hypot(p.x, p.y - by)
            if p.z > -.01 and o < rad_ * .8: need = max(need, p.z + gap - tall * (1 - o / rad_))
    seg = (36, 22, 12, 8)[lod]; fs = ((.015, .2, .4, .6, .8, .93, 1), (.015, .4, .75, 1), (.02, 1), (.02, 1))[lod]
    def rim(t):
        q = math.degrees(t) % 360; return (1 - .30 * max(0, 1 - abs(q - 142) / 26) - .10 * max(0, 1 - abs(q - 300) / 14)) * (1 + .010 * math.sin(q * .23) + .008 * math.sin(q * .61))
    def at(f, t, drop):
        r = f * (1 + (rim(t) - 1) * max(0, (f - .36) / .64)); return m @ V((rad_ * r * math.sin(t), by + rad_ * r * math.cos(t), need + tall * (1 - r) - .012 * max(0, math.cos(t - 2.5)) * f ** 3 - drop))
    ts = [2 * math.pi * i / seg for i in range(seg)]
    hd.grid([[at(f, t, 0) for t in ts] for f in fs], HAT, closed=True, flip=False); hd.grid([[at(f, t, .004) for t in ts] for f in ((.3, .7, 1) if lod < 2 else (.3, 1))], HATIN, closed=True, flip=True, seed=.5)
    if lod < 2: r_ = [at(1, t, .002) for t in ts]; hd.tube(r_ + r_[:1], .0036, HATIN, (5, 3)[lod], .8)
    if lod < 3:                                                                                # cloth strap under the chin
        n = (9, 5, 2)[lod]
        for s in (1, -1):
            a = at(.50, math.radians(90 * s), .006); a = hw.outside(head, a, .010); e = V((s * .010, head.chin.y + .030, head.chin.z - .010)); pts = []
            for i in range(n + 1):
                f = i / n; p = a.lerp(e, f); p.x *= 1 + .30 * math.sin(math.pi * f); p.y += .012 * math.sin(math.pi * f); pts.append(hw.outside(head, p, .006) if f < .8 else p)
            hd.ribbon(pts, V((0, 1, .1)), .026, .004, STRAP, .2 + .1 * s)
    out.append(hd)
    # checked scarf: a thick roll round the neck and two ends in front
    p = Part("Bip01 Spine2"); n, k = ((30, 9), (18, 6), (10, 4), (7, 3))[lod]; rows = []
    for i in range(n):
        a = 2 * math.pi * i / n; dr = V((math.sin(a), -math.cos(a), 0)); f = max(0, -dr.y); c = V((dr.x * .098, .045 + dr.y * .098 * 1.02, 1.500 - .062 * f ** 1.5 + .012 * max(0, dr.y))); rr = .030 + .006 * math.sin(3 * a + 1); up = V((0, 0, 1)); o = (dr + up * .5 * f).normalized(); q = o.cross(dr.cross(up)).normalized()
        rows.append([c + dr * rr * math.cos(t) * 1.05 + up * rr * math.sin(t) * 1.05 for t in (2 * math.pi * j / k for j in range(k))])
    p.grid(rows + rows[:1], SCARF, closed=True, flip=True)
    if lod < 3:
        n = (9, 5, 3)[lod]; k = (4, 2, 1)[lod]
        for s, L in ((1, .235), (-1, .175)):
            rows = []
            for i in range(n + 1):
                f = i / n; z = 1.455 - L * f; row = []
                for j in range(k + 1): b = j / k - .5; x = s * (.014 + .030 * f) + b * (.045 + .040 * f); row.append(surface(tree, x, z, gap=.016 + .006 * math.sin(b * 9 + f * 5 + s) + .010 * (1 - f)))
                rows.append(row)
            p.grid(rows, SCARF, flip=False, seed=.4); p.grid([[q + V((0, .005, 0)) for q in r] for r in rows], SCARF, flip=True, seed=.6)
    out.append(p)
    # the loose tails of the blouse: they start on the jacket's own surface, are slit at both sides and move a little with the legs
    n, k = ((8, 9), (4, 5), (2, 3), (1, 2))[lod]; O = V((0, .015, 0)); top_ = 1.066
    def tail(a, f, inn=0.0):
        dr = V((math.sin(a), -math.cos(a), 0)); r0 = ring_hit(tree, O + V((0, 0, top_ + .003)), dr, .19, .32); r1 = max(r0 - .004, ring_hit(tree, O + V((0, 0, .945)), dr, .215, .32) + .010); z = top_ - .270 * f - .010 * math.sin(a * 5 + 1) * f
        w = .010 * f * (.4 + f) * math.sin(a * 9 + 1.3) + .007 * f * math.sin(a * 17); return O + dr * (r0 + .0015 + (r1 - r0) * smooth(0, .55, f) + .034 * f ** 1.4 + w - inn) + V((0, 0, z))
    for front in (True, False):
        for s in (1, -1):
            p = Part("Bip01 Pelvis"); p.blend = (f"Bip01 {'L' if s > 0 else 'R'} Thigh", lambda v: max(0, (.93 - v.z) / .22) * .55 * min(1, abs(v.x) / .06)); fl = (s > 0) == front; rows, ins = [], []
            for i in range(n + 1):
                f = i / n; an = [math.radians(s * (90 - 11 * f ** 1.3) * j / k) for j in range(k + 1)]; an = an if front else [math.pi - a for a in an]; rows.append([tail(a, f) for a in an]); ins.append([tail(a, f, .004) for a in an])
            p.grid(rows, FLAP, flip=not fl, seed=.1); p.grid(ins, FLAP, flip=fl, seed=.5)
            if lod < 2: p.grid([rows[-1], ins[-1]], FLAP, flip=not fl, seed=.5)
            out.append(p)
    # wooden clogs: thin under the toes, a high heel block, one plastic strap
    Y = (-.152, -.135, -.085, -.030, .010, .040, .062, .100, .122); XC, HW, ZT, ZB_ = (.145, .145, .146, .146, .144, .137, .130, .122, .118), (.024, .038, .048, .046, .042, .038, .036, .035, .026), (.021, .019, .019, .019, .023, .031, .040, .054, .058), (.004, 0, 0, 0, .007, .012, 0, 0, .003)
    for s, k in ((1, "L"), (-1, "R")):
        p = Part(f"Bip01 {k} Foot"); p.blend = (f"Bip01 {k} Toe0", lambda v: (-.085 - v.y) / .05); ys = (Y, Y, Y[::2], (Y[0], Y[3], Y[8]))[lod]; rows = []
        for y in ys: c, h, t, b_ = (lerp(y, Y, q) for q in (XC, HW, ZT, ZB_)); r = .006 if lod < 2 else 0; q = [(-h, b_), (h, b_), (h + r * .3, t - r), (h - r, t), (-h + r, t), (-h - r * .3, t - r)] if lod < 2 else [(-h, b_), (h, b_), (h, t), (-h, t)]; rows.append([V((s * (c + x), y, z)) for x, z in q])
        m = len(rows[0]); p.grid(rows, CLOG, closed=True, flip=s > 0); p.add(rows[0], [tuple(range(m))[::s]], CLOG, None, .2); p.add(rows[-1], [tuple(range(m))[::-s]], CLOG, None, .2)
        if lod < 3:
            m = (10, 6, 4)[lod]; band = []
            for y in ((-.108, -.088, -.066, -.048) if lod < 1 else (-.108, -.048)):
                row = []; c = V((s * lerp(y, Y, XC), y, .020))
                for i in range(m + 1): a = math.pi * i / m; e = V((math.cos(a), 0, math.sin(a))); d_ = ring_hit(tree, c, e, .062, .14); row.append(c + e * (d_ + .005) if 0 < i < m else c + e * .047)
                band.append(row)
            p.grid(band, THONG, flip=True, seed=.3); p.grid([[q - (q - V((s * .146, q.y, .02))).normalized() * .003 for q in r] for r in band], THONG, seed=.6)
        out.append(p)
    if lod < 2:
        p = spine_blend(Part(""))
        for i in range(4): q = surface(tree, .006, 1.355 - i * .082, gap=-.001); p.disc(q, (0, -1, .1), .0075, BUTTON, (9, 6)[lod], .003, .001)
        out.append(p)
    return {"kit": out}


def porter_info(arm, rep):
    at = lambda n: arm.matrix_world @ arm.data.bones["Bip01 " + n].head_local; g = json.load(open(os.path.join(S.WORK, "Porter_grip.json")))
    pts = {"poleOnShoulder": dict(bone="Bip01 Spine2", position=u(CONTACT), fromBone=u(CONTACT - at("Spine2")), direction=u(ALONG)), "poleGripR": dict(bone="Bip01 R Hand", position=u(g["-1"]["center"]), fromBone=u(V(g["-1"]["center"]) - at("R Hand")), direction=u(g["-1"]["axis"])), "mouth": dict(bone="Bip01 Head", position=u(g["mouth"]), fromBone=u(V(g["mouth"]) - at("Head")), direction=[0, 0, 1])}
    rep["anchors"] = dict(axes="Unity, mét, tư thế nghỉ; toạ độ xương = bindpose của xương * position", points=pts)


S.SPECIALS["Porter"] = dict(body="Female_Adult_05", parts=porter_parts, edit=porter_edit, info=porter_info, variants={"": ("kit",)}, limit=(9000, 4000, 1200, 500), scale=(1.0, .60, .40, .28), margin=.003, share=True)


# --- Gánh: pole, baskets, pieces -------------------------------------------------------------
BAMBOO, NODE, LASH, WEAVE, INSIDE, HOOP, ROPE, LEAF, STALK, CABB, TOMATO, GOURD, BANANA, EGGP, STOOL, CORN, HUSK = range(1, 18)
LODS = 3; RIM, BOT = .270, .165; ZR, ZB = -.625, -.855


def blob(p, c, r, mat, seg, rings, axis=(0, 0, 1), squash=1.0, bump=0.0, seed=0.0, tip=0.0):
    q = V(axis).normalized().to_track_quat("Z", "Y").to_matrix(); c = V(c); rows = []; rng = random.Random(int(seed * 1000) + 5)
    for j in range(rings + 1):
        a = math.pi * j / rings; z = -math.cos(a) * squash + tip * max(0, -math.cos(a)) ** 6; k = max(math.sin(a), .02)
        rows.append([c + q @ V((r * k * math.cos(t) * (1 + bump * rng.uniform(-1, 1)), r * k * math.sin(t) * (1 + bump * rng.uniform(-1, 1)), r * z)) for t in (2 * math.pi * i / seg for i in range(seg))])
    p.grid(rows, mat, closed=True, seed=seed); p.add(rows[0], [tuple(reversed(range(seg)))], mat, None, seed); p.add(rows[-1], [tuple(range(seg))], mat, None, seed)


def bent(p, pts, radii, mat, seg, seed):
    """A tube whose radius changes along the way (gourd, banana, stalk)."""
    pts = [V(q) for q in pts]; rows = []; up = V((.13, .2, 1)).normalized()
    for i, q in enumerate(pts):
        d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized(); a = d.cross(up if abs(d.dot(up)) < .95 else V((1, 0, 0))).normalized(); b = d.cross(a); rows.append([q + (a * math.cos(2 * math.pi * k / seg) + b * math.sin(2 * math.pi * k / seg)) * radii[i] for k in range(seg)])
    p.grid(rows, mat, closed=True, seed=seed)
    p.add(rows[0], [tuple(range(seg))[::-1]], mat, None, seed); p.add(rows[-1], [tuple(range(seg))], mat, None, seed)


def greens(p, c, out_, lod, seed, n=11, L=.26):
    """A tied bunch of leafy stalks leaning out of the basket."""
    rng = random.Random(seed); n = max(3, int(n * (1, .6, .35)[lod])); c = V(c); o = V(out_).normalized(); sd = o.cross(V((0, 0, 1))).normalized()
    for i in range(n):
        d = (o + sd * rng.uniform(-.55, .55) + V((0, 0, rng.uniform(-.1, .5)))).normalized(); l = L * rng.uniform(.75, 1.15); q = c + sd * rng.uniform(-.03, .03); e = q + d * l + V((0, 0, -.12 * l * l / L / L * rng.uniform(.4, 1.1))); m = q + d * l * .55
        if lod < 2: p.tube([q, m, e], .0042, STALK, 3, (seed * .13 + i * .07) % 1)
        for k in range((5, 3, 2)[lod]):
            f = .35 + .65 * (k + .5) / (5, 3, 2)[lod]; b = q.lerp(e, f) + V((0, 0, .02 * math.sin(math.pi * f))); a = 2.4 * k + i; w = (sd * math.cos(a) + V((0, 0, 1)) * math.sin(a) * .6 + d * .7).normalized(); s2 = w.cross(V((.1, .2, 1))).normalized(); h = rng.uniform(.055, .085) * (1, 1.25, 1.7)[lod]; wd = h * .30; dn = V((0, 0, -.018))
            pts = [b, b + w * h * .45 + s2 * wd + dn * .4, b + w * h + dn * 1.6, b + w * h * .45 - s2 * wd + dn * .4]; sd_ = (seed * .17 + i * .11 + k * .05) % 1; p.add(pts, [(0, 1, 2, 3)], LEAF, None, sd_); p.add([x - V((0, 0, .0015)) for x in pts], [(3, 2, 1, 0)], LEAF, None, sd_)


def cabbage(p, c, r, lod, seed): blob(p, c, r, CABB, (16, 10, 6)[lod], (9, 6, 4)[lod], (.2, .1, 1), .86, .035, seed)
def tomato(p, c, r, lod, seed): blob(p, c, r, TOMATO, (12, 8, 5)[lod], (7, 5, 3)[lod], (.1 * math.sin(seed * 40), .2, 1), .84, 0, seed)
def eggplant(p, c, d, lod, seed): d = V(d).normalized(); c = V(c); bent(p, [c - d * .10, c - d * .075, c, c + d * .06, c + d * .085], [.006, .020, .030, .026, .008], EGGP, (10, 7, 4)[lod], seed)


def gourd(p, a, b, r, lod, seed):
    a, b = V(a), V(b); n = (10, 6, 3)[lod]; f = [i / n for i in range(n + 1)]; bent(p, [a.lerp(b, x) + V((0, 0, -.03 * math.sin(math.pi * x))) for x in f], [r * lerp(x, (0, .05, .3, .7, .95, 1), (.25, .62, .75, 1, .8, .2)) for x in f], GOURD, (14, 9, 5)[lod], seed)


def bananas(p, c, lod, seed, n=8, yaw=0.0):
    c = V(c); m = (6, 4, 2)[lod]; n = max(3, int(n * (1, .75, .5)[lod])); Rz = Matrix.Rotation(yaw, 3, "Z")
    for i in range(n):
        a = (i / (n - 1) - .5) * 1.9; row = i % 2; d = V((math.sin(a), -math.cos(a) * .9, -.10 - .18 * row)); pts = [c + Rz @ (d * (.02 + .155 * f) + V((0, 0, .055 * math.sin(math.pi * f * .9)))) for f in (k / m for k in range(m + 1))]; r = (1, 1, 1.35)[lod] * .017; bent(p, pts, [r * lerp(k / m, (0, .12, .5, .9, 1), (.35, .85, 1, .75, .3)) for k in range(m + 1)], BANANA, (7, 5, 4)[lod], (seed + i * .09) % 1)
    if lod < 2: blob(p, c, .020, BANANA, 6, 4, seed=.97)


def corn(p, c, d, lod, seed):
    c, d = V(c), V(d).normalized(); g = (10, 7, 4)[lod]; bent(p, [c - d * .08, c - d * .03, c + d * .05, c + d * .09], [.020, .024, .021, .006], CORN, g, seed)
    if lod < 2: bent(p, [c - d * .115, c - d * .06, c - d * .005], [.007, .026, .028], HUSK, g, seed)


def shell(p, lod, keep=None, jag=None, flat=None):
    """The woven basket: outside, inside, base; keep(angle, height share) picks panels, jag lowers the torn edge."""
    seg = (32, 20, 10)[lod]; fs = ((0, .2, .45, .7, 1), (0, .5, 1), (0, 1))[lod]; prof = lambda f: BOT + (RIM - BOT) * (1 - (1 - f) ** 1.9)
    def pt(f, i, inn):
        a = 2 * math.pi * i / seg; top = 1 - (jag(a) if jag else 0); f = f * top; r = prof(f) - (.008 if inn else 0); return V((r * math.sin(a), -r * math.cos(a), ZB + (ZR - ZB) * f + (.006 if inn else 0)))
    for i in range(seg):
        a = 2 * math.pi * (i + .5) / seg
        if keep and not keep(a): continue
        for j in range(len(fs) - 1):
            q = [pt(fs[j], i, 0), pt(fs[j], i + 1, 0), pt(fs[j + 1], i + 1, 0), pt(fs[j + 1], i, 0)]; p.add(q, [(0, 1, 2, 3)], WEAVE)
            q = [pt(fs[j], i, 1), pt(fs[j], i + 1, 1), pt(fs[j + 1], i + 1, 1), pt(fs[j + 1], i, 1)]; p.add(q, [(3, 2, 1, 0)], INSIDE)
    ring = [pt(0, i, 0) for i in range(seg)]; p.add(ring, [tuple(reversed(range(seg)))], WEAVE, None, .5); p.add([q + V((0, 0, .006)) for q in ring], [tuple(range(seg))], INSIDE, None, .5)


def hoop(p, r, z, thick, lod, a0=0.0, a1=360.0, seed=0.0, sag=0.0):
    n = max(3, int((32, 20, 10)[lod] * (a1 - a0) / 360)); p.tube([(r * math.sin(a), -r * math.cos(a), z - sag * (i / n) ** 2) for i, a in enumerate(math.radians(a0 + (a1 - a0) * i / n) for i in range(n + 1))], thick, HOOP, (6, 4, 3)[lod], seed)


def slings(p, lod, whole=(0, 1, 2, 3), torn=()):
    """Four rattan strands from the hanging point (the origin) down round the basket, crossed under it."""
    k = (5, 4, 3)[lod]; r = (.0062, .007, .009)[lod]
    for i in range(4):
        a = math.radians(45 + 90 * i); o = V((math.sin(a), -math.cos(a), 0)); z = V((0, 0, 1)); path = [V((0, 0, -.012)), o * .060 + z * -.16, o * (RIM + .010) + z * (ZR + .012), o * (RIM - .012) + z * (ZR - .09), o * (BOT + .012) + z * (ZB + .004), z * (ZB - .008)]
        if lod == 0: path.insert(2, o * .165 + z * -.40)
        if i in whole: p.tube(path, r, ROPE, k, .2 * i)
        elif i in torn:
            p.tube([path[0], o * .025 + z * -.10, o * .045 + z * -.26, o * .040 + z * -.36], r, ROPE, k, .2 * i); p.tube([o * (RIM + .012) + z * (ZR + .02), o * (RIM + .05) + z * (ZR - .08), o * (RIM + .03) + z * (ZB - .02)], r, ROPE, k, .2 * i)
    n = (10, 7, 4)[lod]; p.tube([(.026 * math.cos(2 * math.pi * i / n), 0, .020 + .032 * math.sin(2 * math.pi * i / n)) for i in range(n + 1)], (.0085, .009, .011)[lod], ROPE, k, .9)


def load_front(p, lod):
    z = ZR
    cabbage(p, (.09, .06, z + .035), .098, lod, .10); cabbage(p, (-.10, .09, z + .030), .090, lod, .35); cabbage(p, (.00, .15, z - .01), .080, lod, .6)
    gourd(p, (-.05, -.03, z + .06), (.30, -.21, z + .115), .050, lod, .2)
    for i, (x, y, h) in enumerate(((-.12, -.08, .015), (-.06, -.13, .010), (-.17, -.02, .012), (-.10, -.16, .0), (-.02, -.10, .035), (-.155, -.105, .030), (.03, -.17, .008))[:(7, 6, 4)[lod]]): tomato(p, (x, y, z + h), .036, lod, .1 + i * .11)
    greens(p, (.10, -.06, z), (.65, -.45, .55), lod, 1); greens(p, (-.14, .08, z), (-.8, .25, .50), lod, 2); greens(p, (.05, .15, z), (.25, .85, .55), lod, 3, 9)


def load_back(p, lod):
    z = ZR
    bananas(p, (-.02, .02, z + .070), lod, .1, 9, .5); bananas(p, (.09, .10, z + .045), lod, .5, 7, 2.6)
    for i, (x, y, d) in enumerate(((-.16, -.04, (.3, 1, .2)), (-.13, -.12, (.8, .5, .1)), (-.19, .05, (0, 1, .35)), (-.09, -.17, (1, .1, .15)), (-.06, -.12, (.9, -.4, .3)))[:(5, 4, 3)[lod]]): eggplant(p, (x, y, z + .02 + .006 * i), d, lod, i * .19)
    for i, (x, y, d) in enumerate(((.15, -.09, (.6, -.6, .5)), (.18, -.02, (.9, -.2, .5)), (.11, -.15, (.2, -.9, .5)), (.19, .06, (.9, .3, .4)))[:(4, 3, 2)[lod]]): corn(p, (x, y, z + .05), d, lod, i * .23)
    greens(p, (-.06, .14, z), (-.35, .85, .5), lod, 4, 10); greens(p, (.10, .12, z), (.8, .5, .45), lod, 5, 8)
    # the little red plastic stool every street seller carries, upside down on top
    c = V((-.04, .10, z + .165)); M = T(c) @ R(math.radians(158), 4, "X") @ R(math.radians(14), 4, "Y") @ R(.5, 4, "Z"); s = .105
    q = lambda x, y, h: M @ V((x, y, h))
    def slab(x0, x1, y0, y1, a, b, seed):
        vs = [q(x, y, h) for h in (a, b) for x, y in ((x0, y0), (x1, y0), (x1, y1), (x0, y1))]; p.add(vs, [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], STOOL, None, seed)
    slab(-s, s, -s, s, .075, .092, .1)
    for sx in (1, -1):
        for sy in (1, -1): vs = [q(sx * (a + b), sy * (a2 + b), h) for h, b in ((-.095, .018), (.076, 0)) for a, a2 in ((s - .024, s - .024), (s, s - .024), (s, s), (s - .024, s))]; f = [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]; p.add(vs, f if sx * sy > 0 else [x[::-1] for x in f], STOOL, None, .4)
    if lod < 2:
        for k in (1, -1): slab(-s - .008, s + .008, k * (s - .004) - .004, k * (s - .004) + .004, -.012, .012, .6); slab(k * (s - .004) - .004, k * (s - .004) + .004, -s - .008, s + .008, -.012, .012, .7)


def pole(lod):
    """A split of old bamboo, thick in the middle, notched at both ends, already bowed by the load. Along Y, front end -Y."""
    p = Part(""); n = (28, 14, 6)[lod]; seg = (10, 7, 5)[lod]; H = ARM_ + .075
    def sec(y, k=1.0, wob=0.0, grow=0.0):
        t = y / H; w, h = (.030 - .010 * t * t) * k + grow, (.0165 - .004 * t * t) * k + grow; c = V((0, y, -.062 * t * t)); return [c + V((w * math.cos(a) * (1 + wob * math.sin(3 * a + y * 90)), 0, h * math.sin(a) * (1 if math.sin(a) > 0 else .55 if k == 1 else .75) * (1 + wob * math.cos(2 * a + y * 70)))) for a in (2 * math.pi * k_ / seg for k_ in range(seg))]
    band = lambda ys, ks, mat, seed, wob=0.0: p.grid([sec(y, 1.0 if k == 1 else k, wob) for y, k in zip(ys, ks)], mat, closed=True, flip=True, seed=seed)
    ends = [-H + 2 * H * i / n for i in range(n + 1)]; band(ends, [1] * (n + 1), BAMBOO, 0.0); p.add(sec(-H), [tuple(range(seg))], BAMBOO, None, .5); p.add(sec(H), [tuple(reversed(range(seg)))], BAMBOO, None, .5)
    if lod < 2:
        for y in (-1.01, -.73, -.45, -.20, .13, .40, .69, .97): band([y - .007, y - .003, y + .002, y + .006] if lod == 0 else [y - .006, y + .006], [1.01, 1.11, 1.09, 1.01] if lod == 0 else [1.07, 1.07], NODE, .2)
        for s in (1, -1):                                                                      # rope wound on both sides of the hanging loop
            for k in (-1, 1): y0 = s * ARM_ + k * .026; ys = [y0 + .0045 * q for q in (range(-3, 4) if lod == 0 else (-2, 2))]; band(ys, [1.02, 1.30, 1.16, 1.32, 1.16, 1.30, 1.02] if lod == 0 else [1.25, 1.25], ROPE, .5)
        ys = [-.115, -.108, -.07, -.03, .01, .05, .085, .118, .124] if lod == 0 else [-.115, 0, .12]; band(ys, [1.05, 1.24, 1.32, 1.26, 1.34, 1.24, 1.33, 1.25, 1.05] if lod == 0 else [1.24, 1.32, 1.24], LASH, .7, .05)            # rag where it lies on the shoulder
    return p


def groups(lod):
    g = {"Pole": pole(lod)}; f, b, fb, bb = (Part("") for _ in range(4))
    for p in (f, b): shell(p, lod); hoop(p, RIM + .002, ZR, .0095, lod); slings(p, lod)
    if lod < 2:
        for p in (f, b): hoop(p, BOT + (RIM - BOT) * .82, ZB + (ZR - ZB) * .5, .006, lod, seed=.3); hoop(p, BOT + .004, ZB + .008, .008, lod, seed=.6)
    load_front(f, lod); load_back(b, lod); g["Basket_Front"], g["Basket_Back"] = f, b
    for p, sd, a0 in ((fb, 3, 0), (bb, 8, 200)):
        rng = random.Random(sd); hole = lambda a, a0=a0: abs((math.degrees(a) - a0 - 60 + 180) % 360 - 180); shell(p, lod, keep=lambda a: hole(a) > 62, jag=lambda a: max(0, 1 - (hole(a) - 55) / 60) * .55 + .08 * abs(math.sin(a * 9)) if hole(a) < 130 else 0)
        hoop(p, RIM + .002, ZR, .0095, lod, a0 + 160, a0 + 330); hoop(p, RIM + .015, ZR, .0085, lod, a0 + 330, a0 + 400, .4, .15); slings(p, lod, (0, 2) if sd == 3 else (1, 3), (1, 3) if sd == 3 else (0, 2))
    greens(fb, (.02, .12, ZB + .06), (.2, .9, .35), lod, 6, 7, .2); cabbage(fb, (.03, .05, ZB + .07), .075, lod, .8); greens(bb, (-.05, .02, ZB + .05), (-.7, -.5, .4), lod, 7, 7, .2); eggplant(bb, (.05, -.02, ZB + .045), (1, .5, .1), lod, .3)
    g["Basket_Front_Broken"], g["Basket_Back_Broken"] = fb, bb
    c = V((0, 0, 0)); d = {k: Part("") for k in ("Shard", "Rim", "Cabbage", "Gourd", "Tomato", "Bananas")}
    seg, m = (9, 6, 3)[lod], (4, 3, 1)[lod]; rows = []                                         # a torn panel of the basket
    for j in range(m + 1):
        f = j / m; r = BOT + (RIM - BOT) * (1 - (1 - f) ** 1.9); rows.append([V((r * math.sin(a), -r * math.cos(a) + .22, ZB + (ZR - ZB) * f - ZB - .115 + (.03 * math.sin(i * 2.7) if j == m else .012 * math.sin(i * 1.9)))) for i, a in enumerate(math.radians(-42 + 84 * i / seg + 5 * math.sin(j * 2.2)) for i in range(seg + 1))])
    d["Shard"].grid(rows, WEAVE); d["Shard"].grid([[q + V((0, .007, 0)) for q in r] for r in rows], INSIDE, flip=True)
    n = (14, 8, 4)[lod]; d["Rim"].tube([(RIM * math.sin(a), -RIM * math.cos(a) + .21, .02 * math.sin(3 * a)) for a in (math.radians(-65 + 130 * i / n) for i in range(n + 1))], .0095, HOOP, (6, 4, 3)[lod]); d["Rim"].tube([(-.10, -.035, .012), (-.13, .05, .03), (-.07, .12, .0), (-.01, .10, -.01)], .0065, ROPE, (5, 4, 3)[lod], .3)
    cabbage(d["Cabbage"], c, .088, lod, .10); gourd(d["Gourd"], (-.17, 0, 0), (.17, 0, .02), .048, lod, .2); tomato(d["Tomato"], c, .036, lod, .21); bananas(d["Bananas"], (0, .07, 0), lod, .1, 7)
    for k, p in d.items(): g["Piece_" + k] = p
    return g


def props_bake():
    lib.reset_scene(); obs = {}
    for lod in range(LODS):
        for g, p in groups(lod).items(): p.m = [x / 2 for x in p.m]; obs[g, lod] = p.object(f"{g}_{lod}")
    print("BAKED tris", {f"{g}{l}": lib.triangle_count(o.data) for (g, l), o in obs.items()}, flush=True)
    S.STRIP = 1.0; S.LOW = (ROPE, STALK, INSIDE); S.SAME = (LEAF, STALK, ROPE, TOMATO); S.unwrap(obs, (1.0, .45, .28), .0012, True); os.makedirs(S.WORK, exist_ok=True)
    # one bake for all: a joined copy with every piece standing apart (positions are read from an attribute, so moving them is free)
    made = []
    for i, o in enumerate(obs.values()): c = o.copy(); c.data = o.data.copy(); bpy.context.scene.collection.objects.link(c); c.data.transform(T((3.0 * i, 40, 0))); made.append(c)
    kit.only(*made); bpy.ops.object.join(); j = made[0]; S.passes("Props", [j], lambda o: ()); bpy.data.objects.remove(j); bpy.ops.wm.save_as_mainfile(filepath=os.path.join(S.WORK, "Props.blend"))


def props_finish():
    folder = os.path.join(S.OUT, "Special_Porter"); os.makedirs(folder, exist_ok=True); rep, bad, sizes = {}, [], {}; bpy.ops.wm.open_mainfile(filepath=os.path.join(S.WORK, "Props.blend")); mat = bpy.data.materials.new("M_Special_Porter_Props"); names = sorted({o.name.rsplit("_", 1)[0] for o in bpy.data.objects if o.type == "MESH"})
    for g in names:
        name = "MS_Special_Porter_" + g; obs = []
        for lod in range(LODS):
            me = bpy.data.objects[f"{g}_{lod}"].data.copy()
            for a in ("P0", "N0", "ID"): me.attributes.remove(me.attributes[a])
            me.materials.clear(); me.materials.append(mat); me.name = f"{name}_LOD{lod}"; o = bpy.data.objects.new(me.name, me); bpy.context.scene.collection.objects.link(o); obs.append(o)
        S.export_static(os.path.join(folder, name + ".fbx"), obs); lo, hi = lib.bounds([v.co for v in obs[0].data.vertices]); t = [lib.triangle_count(o.data) for o in obs]; sizes[name] = (lo, hi); a, b = u(lo), u(hi)
        rep[name] = dict(lods=[dict(triangles=x) for x in t], boundsMin=[min(x, y) for x, y in zip(a, b)], boundsMax=[max(x, y) for x, y in zip(a, b)]); uv = [c for o in obs for q in o.data.uv_layers[0].data for c in q.uv]
        if min(uv) < -.001 or max(uv) > 1.001: bad.append(name + " UV ngoài 0..1")
        print("CHECK", name, t)
    for name, (lo, hi) in sizes.items():
        new = lib.import_model(os.path.join(folder, name + ".fbx")); bpy.context.view_layer.update(); o = next(o for o in new if o.name.split(".")[0].endswith("LOD0")); l2, h2 = lib.bounds([o.matrix_world @ v.co for v in o.data.vertices])
        if len([o for o in new if o.type == "MESH"]) != LODS: bad.append(name + " thiếu LOD")
        if max(abs(a - b) for a, b in zip([*l2, *h2], [*lo, *hi])) > 1e-3: bad.append(name + " đọc lại lệch")
        for q in new: bpy.data.objects.remove(q)
    end = -.062 * (ARM_ / (ARM_ + .075)) ** 2 - .018
    rep["layout"] = dict(axes="Unity, mét. Đòn: gốc ở điểm tựa vai, +z về thúng trước. Thúng: gốc ở điểm treo, thả xuống -y", poleYawDegrees=35, poleYawNote="từ hướng đi (+z) quay sang phải (+x) của nó: thúng trước ở trước-phải, thúng sau ở sau-trái, đòn đi sau gáy",
                         hangFront=[0, round(end, 4), ARM_], hangBack=[0, round(end, 4), -ARM_], basketHitCenter=[0, -DROP, 0], basketHitRadius=.34, basketRimRadius=RIM, basketBottom=ZB - .015, breakBurst=[0, -DROP, 0], pieces=[n for n in names if n.startswith("Piece")], piecesPerBreak=dict(front=["Shard", "Rim", "Cabbage", "Gourd", "Tomato", "Tomato"], back=["Shard", "Rim", "Bananas", "Bananas"]))
    json.dump(rep, open(os.path.join(folder, "special_porter_props.json"), "w", encoding="utf-8"), indent=1, ensure_ascii=False); print("CHECK Props", bad or "DAT")
    if bad: print("LOI", bad); raise SystemExit(1)


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    if a[0] == "preview":
        import special_clips_54; special_clips_54.sheet(*a[1:])
    elif a[1] == "Props": {"bake": props_bake, "finish": props_finish}[a[0]]()
    else: {"bake": S.bake, "finish": S.finish}[a[0]](a[1])
